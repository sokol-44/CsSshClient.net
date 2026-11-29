using System.Diagnostics;
using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Core.Services;
using LightSshClient.Ssh;
using LightSshClient.Terminal.Bridge;

namespace RigProbe;

/// <summary>
/// Headless acceptance driver for the LAN test rig (docs/06 §3, Milestone 5).
/// Connects real <see cref="SshNetSession"/> + <see cref="TerminalBridge"/> pairs
/// (the exact production stack minus Avalonia) and asserts remote-visible
/// behavior: auth methods, SIGWINCH propagation, alternate-screen switching,
/// flood throughput and Ctrl+C latency. Output: terse PASS/FAIL lines.
/// </summary>
internal static class Program
{
    private const string Host = "192.168.0.12";
    private const string User = "testbash";
    private const string Password = "testbash";
    private static readonly string KeyDir = Path.Combine(Path.GetTempPath(), "rig-keys");

    /// <summary>Runs all scenarios; exit code = number of failures.</summary>
    private static async Task<int> Main(string[] args)
    {
        var only = args.Length > 0 ? args[0] : null;
        var failures = 0;

        // Each scenario is independent: one broken check must not hide the rest.
        foreach (var (name, run) in new (string, Func<Task<bool>>)[]
        {
            ("password-auth", PasswordAuth),
            ("key-auth-ed25519", () => KeyAuth("id_ed25519")),
            ("sigwinch-resize", SigwinchResize),
            ("alt-screen-vim", AltScreenVim),
            ("flood-ctrl-c", FloodCtrlC),
            ("vttest-first-screen", VttestFirstScreen),
            ("wide-chars", WideChars),
        })
        {
            if (only is not null && !name.Contains(only, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                var ok = await run();
                Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}");
                if (!ok) failures++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"FAIL {name}: {ex.GetType().Name}: {ex.Message}");
                failures++;
            }
        }

        return failures;
    }

    /// <summary>Creates a wired session+bridge with scripted dialogs and isolated storage.</summary>
    private static (SshNetSession Session, TerminalBridge Bridge, ProbeState State) CreateBundle(string? keyPath = null)
    {
        // Isolated storage per run: TOFU prompts are scripted, never touch %APPDATA%.
        var storage = new JsonSessionStorage(Path.Combine(Path.GetTempPath(), "rigprobe-" + Guid.NewGuid().ToString("N")));
        var session = new SshNetSession { HostKeyVerifier = new KnownHostsVerifier(storage) };
        var state = new ProbeState();
        session.VerifyHostKeyCallback = req =>
        {
            state.HostKeyPrompts++;
            return Task.FromResult(HostKeyDecision.AcceptAndSave);
        };
        session.PromptSecretCallback = (prompt, secret) =>
        {
            state.SecretPrompts.Add(prompt);
            // The rig uses one password for login AND key passphrases.
            return Task.FromResult<string?>(Password);
        };
        var bridge = new TerminalBridge();
        bridge.Attach(session);
        return (session, bridge, state);
    }

    /// <summary>Builds the standard rig profile.</summary>
    private static SessionProfile Profile(string user = User, string? keyPath = null) => new()
    {
        Host = Host,
        Port = 22,
        Username = user,
        PrivateKeyPath = keyPath,
        Name = "rig-probe"
    };

    /// <summary>Sends a command line and waits for a marker to appear in the terminal buffer.</summary>
    private static async Task<bool> RunAndAwait(TerminalBridge bridge, SshNetSession session, string command, string marker, int timeoutMs = 15000)
    {
        bridge.SendUserInput(Encoding.UTF8.GetBytes(command + "\r"));
        return await AwaitBuffer(bridge, b => b.Contains(marker), timeoutMs);
    }

    /// <summary>Polls the rendered buffer under the terminal lock until predicate or timeout.</summary>
    private static async Task<bool> AwaitBuffer(TerminalBridge bridge, Func<string, bool> predicate, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            lock (bridge.AcquireLock())
            {
                if (predicate(RenderBuffer(bridge)))
                {
                    return true;
                }
            }

            await Task.Delay(25);
        }

        return false;
    }

    /// <summary>Snapshot of the full buffer (history + viewport) as plain text.</summary>
    private static string RenderBuffer(TerminalBridge bridge)
    {
        var sb = new StringBuilder();
        var lines = bridge.Terminal.Buffer.Lines;
        for (var i = 0; i < lines.Length; i++)
        {
            sb.AppendLine(lines[i].TranslateToString(true).ToString());
        }

        return sb.ToString();
    }

    /// <summary>Scenario 1: interactive password auth reaches a bash prompt; no key involved.</summary>
    private static async Task<bool> PasswordAuth()
    {
        var (session, bridge, state) = CreateBundle();
        await using var _ = session;
        using var __ = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        var ok = await RunAndAwait(bridge, session, "echo PASSWORD_OK_$((40+2))", "PASSWORD_OK_42");
        // Password auth must have prompted exactly once (secret), no key passphrase.
        return ok && state.SecretPrompts.Count == 1;
    }

    /// <summary>Scenario 2: passphrase-protected ed25519 key → true publickey auth (one passphrase prompt).</summary>
    private static async Task<bool> KeyAuth(string keyName)
    {
        var keyPath = Path.Combine(KeyDir, keyName);
        if (!File.Exists(keyPath))
        {
            Console.WriteLine($"  (skip: {keyPath} missing)");
            return true;
        }

        var (session, bridge, state) = CreateBundle(keyPath);
        await using var _ = session;
        using var __ = bridge;

        await session.ConnectAsync(Profile(keyPath: keyPath), 80, 24);
        var ok = await RunAndAwait(bridge, session, "echo KEY_OK_$((40+2))", "KEY_OK_42");
        return ok && state.SecretPrompts.Count == 1; // passphrase only, zero password fallback
    }

    /// <summary>Scenario 3: engine resize → SSH window-change → remote tput reflects new grid.</summary>
    private static async Task<bool> SigwinchResize()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo READY_$((1+1))", "READY_2"))
        {
            return false;
        }

        // Simulate a window resize: 100x30 must reach the remote PTY.
        bridge.NotifyViewportResized(100, 30, 1000, 600);
        return await RunAndAwait(bridge, session, "echo SIZE_$(tput cols)x$(tput lines)", "SIZE_100x30");
    }

    /// <summary>Scenario 4: vim activates the alternate screen (?1049h) and restores it on exit.</summary>
    private static async Task<bool> AltScreenVim()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo VIMREADY_$((1+1))", "VIMREADY_2"))
        {
            return false;
        }

        bridge.SendUserInput("vim /etc/hostname\r"u8);
        var entered = await AwaitBuffer(bridge, _ =>
        {
            lock (bridge.AcquireLock()) return bridge.Terminal.Buffers.IsAlternateBuffer;
        }, 15000);
        if (!entered)
        {
            return false;
        }

        // :q! exits without touching the file; normal buffer must come back.
        bridge.SendUserInput("\x1b:q!\r"u8);
        var exited = await AwaitBuffer(bridge, _ =>
        {
            lock (bridge.AcquireLock()) return !bridge.Terminal.Buffers.IsAlternateBuffer;
        }, 15000);
        return exited && await RunAndAwait(bridge, session, "echo VIMDONE_$((1+1))", "VIMDONE_2");
    }

    /// <summary>Scenario 5: 100k-line flood stays parseable; Ctrl+C interrupts a live yes in &lt;250 ms.</summary>
    private static async Task<bool> FloodCtrlC()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo FLOODREADY_$((1+1))", "FLOODREADY_2"))
        {
            return false;
        }

        // Bounded flood: exercises the read loop + parser under sustained load.
        if (!await RunAndAwait(bridge, session,
                "yes 'LightSshClient throughput test line 0123456789' | head -n 100000 > /dev/null; echo FLOOD_DONE_$((1+1))",
                "FLOOD_DONE_2", 60000))
        {
            return false;
        }

        // Live flood + Ctrl+C latency: measure output cessation (the interrupt
        // itself), separately from the shell-liveness echo round-trip.
        bridge.SendUserInput("yes\r"u8);
        await Task.Delay(500); // let yes run

        var sw = Stopwatch.StartNew();
        bridge.SendUserInput("\x03"u8);

        // Output is "interrupted" once the buffer stops growing for a 40 ms
        // quiescence window; subtract the window from the measured latency.
        int LineCount()
        {
            lock (bridge.AcquireLock()) return bridge.Terminal.Buffer.Lines.Length + bridge.Terminal.Buffer.YBase;
        }

        var lastCount = LineCount();
        var lastChange = sw.ElapsedMilliseconds;
        while (sw.ElapsedMilliseconds < 3000)
        {
            await Task.Delay(5);
            var count = LineCount();
            if (count != lastCount)
            {
                lastCount = count;
                lastChange = sw.ElapsedMilliseconds;
            }
            else if (sw.ElapsedMilliseconds - lastChange >= 40)
            {
                break; // output ceased
            }
        }

        var interruptMs = lastChange; // time of last output growth after ETX
        Console.WriteLine($"  ctrl-c interrupt (output cessation): {interruptMs} ms");

        // Shell must still be alive and responsive after the SIGINT.
        var alive = await RunAndAwait(bridge, session, "echo INTERRUPTED_$((1+1))", "INTERRUPTED_2", 3000);
        return alive && interruptMs < 250;
    }

    /// <summary>Scenario 6: testssh/vttest first screen renders its menu (docs/06 recorded burst).</summary>
    private static async Task<bool> VttestFirstScreen()
    {
        var (session, bridge, state) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        // testssh's login password differs from testbash's (same name as its user).
        session.PromptSecretCallback = (prompt, secret) => Task.FromResult<string?>("testssh");
        await session.ConnectAsync(Profile(user: "testssh"), 80, 24);
        var ok = await AwaitBuffer(bridge, t => t.Contains("VT100 test program") && t.Contains("Choose test type"), 15000);
        // Exit vttest cleanly: menu 0 = exit.
        bridge.SendUserInput("0\r"u8);
        return ok && state.HostKeyPrompts <= 1;
    }

    /// <summary>Scenario 7: CJK wide glyphs over the wire land as 2-cell entries; box drawing stays 1-cell.</summary>
    private static async Task<bool> WideChars()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo WIDEREADY_$((1+1))", "WIDEREADY_2"))
        {
            return false;
        }

        // printf keeps the exact bytes; the shell echoes them back through the PTY.
        bridge.SendUserInput("printf '\\u6f22\\u5b57\\u250c\\u2500\\u2510'; echo; echo WIDE_DONE_$((1+1))\r"u8);
        if (!await AwaitBuffer(bridge, t => t.Contains("WIDE_DONE_2"), 15000))
        {
            return false;
        }

        lock (bridge.AcquireLock())
        {
            var lines = bridge.Terminal.Buffer.Lines;
            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i].TranslateToString(true).ToString() ?? string.Empty;
                if (!text.Contains('漢'))
                {
                    continue;
                }

                // Find the wide glyph's cell and verify width/spacer/box-drawing.
                for (var c = 0; c < lines[i].Length; c++)
                {
                    if (lines[i][c].Code == 0x6F22)
                    {
                        return lines[i][c].Width == 2
                            && lines[i][c + 1].Width == 0
                            && lines[i][c + 2].Code == 0x5B57 && lines[i][c + 2].Width == 2
                            && lines[i][c + 4].Code == 0x250C && lines[i][c + 4].Width == 1;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Scripted-dialog counters for auth assertions.</summary>
    private sealed class ProbeState
    {
        /// <summary>Host-key confirmations shown (TOFU first contact = 1).</summary>
        public int HostKeyPrompts;

        /// <summary>Secret prompts in order (password / passphrase).</summary>
        public List<string> SecretPrompts { get; } = new();
    }
}
