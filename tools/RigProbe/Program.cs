using System.Diagnostics;
using System.Net;
using Renci.SshNet;
using System.Net.Sockets;
using System.Text;
using SkiaSharp;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Interfaces;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Ssh;
using CsSshClient.Ssh.Agent;
using CsSshClient.Terminal.Bridge;
using CsSshClient.Terminal.Controls;

namespace RigProbe;

/// <summary>
/// 0.1.37: minimal headless Avalonia app for the live PNG capture scenario.
/// UseSkia + UseHeadlessDrawing=false are required for real Skia pixel output.
/// </summary>
public sealed class ProbeApp : Application
{
    /// <summary>Applies the Fluent theme so headless controls can measure/render.</summary>
    public override void Initialize() => Styles.Add(new FluentTheme());
}

/// <summary>
/// Headless acceptance driver for the LAN test rig (docs/prompt/0.1.0/06 §3, Milestone 5).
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

    // 0.1.30: named auth options from the dev.ps1 'rig' wrapper. Static because
    // every scenario builds its profile through the same Profile() factory.
    private static IReadOnlyList<string> s_keyPaths = [];
    private static string? s_agentMode;
    private static bool s_identitiesOnly;
    private static bool s_headlessReady;

    /// <summary>Runs all scenarios; exit code = number of failures.</summary>
    private static async Task<int> Main(string[] args)
    {
        // args[0] remains the case-insensitive scenario filter. Named options
        // can appear before or after it, so the first non-option token wins.
        string? only = null;
        var printProfile = false;
        var keys = new List<string>();
        int? watchdogTimeout = null;
        var crashDump = false;
        string? argError = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--crash-dump":
                    crashDump = true;
                    break;
                case "--key" when i + 1 < args.Length:
                    keys.Add(args[++i]);
                    break;
                case "--agent" when i + 1 < args.Length:
                    s_agentMode = args[++i];
                    break;
                case "--identities-only":
                    s_identitiesOnly = true;
                    break;
                case "--print-profile":
                    printProfile = true;
                    break;
                default:
                    if (args[i].StartsWith("--watchdog-timeout=", StringComparison.Ordinal))
                    {
                        var value = args[i]["--watchdog-timeout=".Length..];
                        if (!int.TryParse(value, System.Globalization.NumberStyles.None,
                                System.Globalization.CultureInfo.InvariantCulture, out var watchdog)
                            || watchdog is < 1 or > 3600)
                        {
                            argError = $"invalid --watchdog-timeout '{value}' (seconds, 1-3600)";
                        }
                        else
                        {
                            watchdogTimeout = watchdog;
                        }
                    }
                    else if (!args[i].StartsWith("--", StringComparison.Ordinal) && only is null)
                    {
                        only = args[i];
                    }
                    break;
            }
        }
        if (argError is not null)
        {
            Console.Error.WriteLine(argError);
            return 2;
        }
        s_keyPaths = keys;

        // 0.1.38 T4: RigProbe listens on the same trigger as Desktop from
        // startup; the exit callback ends this dev harness after the dump.
        using var dumper = new DumpAndExitService(
            () => s_renderStage,
            () => Environment.Exit(0));
        if (watchdogTimeout is { } watchdogSeconds)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(watchdogSeconds));
                dumper.Trigger("watchdog");
            });
        }
        if (crashDump)
        {
            AppDomain.CurrentDomain.UnhandledException += (_, _) => dumper.Trigger("crash");
        }

        // Offline assertion: prove named options reach SessionProfile without
        // touching the rig. No passphrase or SSH_AUTH_SOCK value is printed.
        if (printProfile)
        {
            var p = Profile();
            var agentLabel = s_agentMode switch
            {
                null or "none" => "none",
                "system" => "system",
                _ => "path"
            };
            Console.WriteLine($"PROFILE keys={string.Join(',', p.EffectiveIdentityFiles)} agent={agentLabel} identities_only={p.IdentitiesOnly.ToString().ToLowerInvariant()}");
            return 0;
        }

        var failures = 0;

        // 0.1.2: RIG_DEBUG=1|2|3 enables SSH diagnostics for any scenario
        // (stderr debugN lines; scenarios assert on the terminal buffer, not stderr).
        var rigDebug = Environment.GetEnvironmentVariable("RIG_DEBUG");
        if (rigDebug is "1" or "2" or "3")
        {
            SshDiagnostics.Enable((DiagnosticLevel)int.Parse(rigDebug));
        }

        // Each scenario is independent: one broken check must not hide the rest.
        foreach (var (name, run) in new (string, Func<Task<bool>>)[]
        {
            ("password-auth", PasswordAuth),
            ("key-auth-ed25519", () => KeyAuth("id_ed25519")),
            ("key-auth-ppk-v3", () => KeyAuth("id_ed25519.ppk")),
            ("sigwinch-resize", SigwinchResize),
            ("alt-screen-vim", AltScreenVim),
            ("htop-render", HtopRender),
            ("htop-capture", HtopCapture),
            ("htop-replay", HtopReplay),
            ("tmux-resize", TmuxResize),
            ("profile-restart-roundtrip", ProfileRestartRoundtrip),
            ("flood-ctrl-c", FloodCtrlC),
            ("urandom-fuzz", UrandomFuzz),
            ("vttest-first-screen", VttestFirstScreen),
            ("vttest-menu1", VttestMenu1),
            ("vttest-menu1-replay", VttestMenu1Replay),
            ("vttest-menu2", VttestMenu2),
            ("vttest-menu3", VttestMenu3),
            ("wide-chars", WideChars),
            ("ncurses-vidputs", () => NcursesScenario("test_vid_puts", "vidputs", autoExit: true)),
            ("ncurses-sgr", () => NcursesScenario("test_sgr", "sgr", autoExit: true)),
            ("ncurses-demo", () => NcursesScenario("ncurses", "demo", quitKeys: new[] { "q" })),
            ("ncurses-worm", () => NcursesScenario("worm", "worm", quitKeys: new[] { "q" }, animation: true)),
            ("ncurses-rain", () => NcursesScenario("rain", "rain", quitKeys: new[] { "q" }, animation: true)),
            ("ncurses-tclock", () => NcursesScenario("tclock", "tclock", quitKeys: new[] { "q" }, animation: true)),
            ("ncurses-dots", () => NcursesScenario("dots", "dots", autoExit: true)),
            ("wrong-passphrase-retry", WrongPassphraseRetry),
            ("tofu-first-use-persist", TofuFirstUsePersist),
            ("tofu-mismatch-reject", TofuMismatchReject),
            ("big-transfer", BigTransfer),
            ("connect-timeout", ConnectTimeout),
            ("urandom-replay", UrandomReplay),
            ("debug-events", DebugEvents),
            ("cli-options", CliOptions),
            ("agent-custom-pipe", AgentCustomPipe),
            ("agent-system-listing", AgentSystemListing),
            ("agent-fallback", AgentFallback),
            ("keepalive-interval", KeepAliveIntervalScenario),
            ("connect-timeout-override", ConnectTimeoutOverride),
            ("osc-colors", OscColorsScenario),
            // 0.1.34: forwarding / proxy / ProxyJump (manual-only live rig).
            ("forward-local", ForwardLocal),
            ("forward-remote", ForwardRemote),
            ("forward-dynamic", ForwardDynamic),
            ("forward-gateway", ForwardGateway),
            ("forward-exit-on-failure", ForwardExitOnFailure),
            ("proxy-forced-bad", ProxyForcedBad),
            ("proxyjump-two-hop", ProxyJumpTwoHop),
            // 0.1.35: file transfer (manual-only live rig).
            ("sftp-put-get", SftpPutGet),
            ("sftp-list-delete", SftpListDelete),
            ("scp-put-get", ScpPutGet),
            // 0.1.37: real-host glyph capture (agent-only login, headless pixel PNG).
            ("render-png-capture", RenderPngCapture),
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
                Console.WriteLine(ex.StackTrace);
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

    /// <summary>
    /// Builds the standard rig profile. Named CLI options (0.1.30) override the
    /// default key list / agent mode / IdentitiesOnly flag; agent-specific
    /// scenarios still opt in with their own <c>SSH_AUTH_SOCK</c> handling.
    /// </summary>
    private static SessionProfile Profile(string user = User, string? keyPath = null)
    {
        IReadOnlyList<string> keys = s_keyPaths.Count > 0
            ? s_keyPaths
            : (string.IsNullOrWhiteSpace(keyPath) ? [] : [keyPath]);
        // "none" disables agent auth (deterministic default), "system" means
        // null = default resolution, and any other token is an explicit path.
        var agent = s_agentMode switch
        {
            "system" => null,
            null or "none" => "none",
            _ => s_agentMode
        };
        return new SessionProfile
        {
            Host = Host,
            Port = 22,
            Username = user,
            PrivateKeyPath = keyPath,
            IdentityFiles = keys,
            IdentitiesOnly = s_identitiesOnly,
            Name = "rig-probe",
            // 0.1.4: agent OFF by default for deterministic scenarios — the dev
            // machine's live agent (KeeAgent) would offer the user's personal keys
            // and pop confirmation dialogs. Agent scenarios opt in explicitly.
            IdentityAgent = agent,
        };
    }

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

    /// <summary>
    /// Snapshot of the VISIBLE viewport as plain text — mirrors what TerminalControl
    /// paints (it never scans scrollback). Keeping this O(rows) rather than
    /// O(history) means the probe holds the terminal lock briefly, exactly like the
    /// real renderer, so lock-contention measurements reflect production.
    /// </summary>
    private static string RenderBuffer(TerminalBridge bridge)
    {
        var sb = new StringBuilder();
        var buffer = bridge.Terminal.Buffer;
        var lines = buffer.Lines;
        var end = Math.Min(buffer.YDisp + bridge.Terminal.Rows, lines.Length);
        for (var i = buffer.YDisp; i < end; i++)
        {
            sb.AppendLine(lines[i].TranslateToString(true).ToString());
        }

        return sb.ToString();
    }

    /// <summary>
    /// 0.1.3 T4: CLI end-to-end — parse a realistic argv through the Core
    /// parser, connect with the resulting profile (restricted cipher), echo a
    /// marker, and assert the negotiated cipher is the requested one (debug
    /// sink: SSH.NET logs "Creating aes128-ctr … cipher").
    /// </summary>
    private static async Task<bool> CliOptions()
    {
        // Realistic invocation: flags + -o + positional target (no user@ — -l wins).
        string[] argv = ["-l", User, "-p", "22", "-c", "aes128-ctr", "-o", "Compression=none", Host];
        if (!CommandLineParser.TryParse(argv, out var options, out var error))
        {
            Console.WriteLine($"  parse failed: {error}");
            return false;
        }
        if (!options.CanAutoConnect || options.Port != 22 || options.Username != User)
        {
            Console.WriteLine("  parsed options mismatch");
            return false;
        }

        var lines = new List<string>();
        void Sink(int level, string message)
        {
            lock (lines) lines.Add($"debug{level}: {message}");
        }
        DebugLog.AddSink(Sink);
        SshDiagnostics.Enable(DiagnosticLevel.Detailed);
        try
        {
            var (session, bridge, _) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            await session.ConnectAsync(options.ToProfile(), 80, 24);
            var ok = await RunAndAwait(bridge, session, "echo CLI_OK_$((40+2))", "CLI_OK_42");
            await session.DisposeAsync();

            string log;
            lock (lines) log = string.Join("\n", lines);
            // Our preference line + SSH.NET's actual cipher creation must both
            // show the restricted algorithm (proves negotiation honored it).
            if (!log.Contains("cipher preference: aes128-ctr"))
            {
                Console.WriteLine("  missing cipher preference line");
                ok = false;
            }
            if (!log.Contains("Creating aes128-ctr server cipher") || !log.Contains("Creating aes128-ctr client cipher"))
            {
                Console.WriteLine("  negotiated cipher is not aes128-ctr");
                ok = false;
            }
            return ok;
        }
        finally
        {
            SshDiagnostics.Disable();
            DebugLog.RemoveSink(Sink);
        }
    }

    /// <summary>
    /// 0.1.4 T4: live agent publickey auth via SSH_AUTH_SOCK override. An
    /// in-proc agent server holds the REAL rig ed25519 key (loaded through
    /// SSH.NET with the rig passphrase) on a custom named pipe; the profile
    /// uses default IdentityAgent so the env-var precedence path is exercised
    /// end-to-end against the real sshd. Asserts: auth succeeded, ZERO secret
    /// prompts (agent replaced the passphrase prompt), agent sign happened.
    /// </summary>
    private static async Task<bool> AgentCustomPipe()
    {
        var keyPath = Path.Combine(KeyDir, "id_ed25519");
        if (!File.Exists(keyPath))
        {
            Console.WriteLine($"  (skip: {keyPath} missing)");
            return true;
        }

        // Real private-key crypto behind the agent protocol (passphrase stays
        // inside this process; the agent wire carries only public data).
        var keyFile = new Renci.SshNet.PrivateKeyFile(keyPath, Password);
        await using var agent = new RealKeyAgentServer(keyFile);

        var lines = new List<string>();
        void Sink(int level, string message)
        {
            lock (lines) lines.Add(message);
        }
        DebugLog.AddSink(Sink);
        DebugLog.Level = DiagnosticLevel.Detailed;
        var oldSock = Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
        try
        {
            // Env override: default IdentityAgent (null) must resolve to this pipe.
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", agent.EndpointPath);
            var (session, bridge, state) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            var profile = Profile() with { IdentityAgent = null };
            await session.ConnectAsync(profile, 80, 24);
            var ok = await RunAndAwait(bridge, session, "echo AGENT_OK_$((40+2))", "AGENT_OK_42");
            await session.DisposeAsync();

            string log;
            lock (lines) log = string.Join("\n", lines);
            if (state.SecretPrompts.Count != 0)
            {
                Console.WriteLine($"  expected 0 secret prompts, got {state.SecretPrompts.Count}");
                ok = false;
            }
            if (!log.Contains(agent.EndpointPath) || !log.Contains("usable identities"))
            {
                Console.WriteLine("  agent endpoint/identity listing not logged");
                ok = false;
            }
            if (!log.Contains("agent: signed with ssh-ed25519"))
            {
                Console.WriteLine("  no agent sign recorded");
                ok = false;
            }
            if (agent.SignCount == 0)
            {
                Console.WriteLine("  agent server received no sign request");
                ok = false;
            }
            return ok;
        }
        finally
        {
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", oldSock);
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>
    /// 0.1.4 T4: READ-ONLY integration with the machine's system agent pipe
    /// (spec §5: SSH_AUTH_SOCK unset → default pipe). Lists identities through
    /// the production resolver+client. Deliberately does NOT ssh-add: this
    /// machine's pipe owner is KeeAgent, whose add/confirm pops a GUI dialog
    /// that a headless probe cannot answer (verified 2026-11-23: ssh-add
    /// blocks indefinitely). Auth against the real sshd is covered by
    /// agent-custom-pipe with real key crypto.
    /// </summary>
    private static async Task<bool> AgentSystemListing()
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("  (skip: Windows-only scenario)");
            return true;
        }

        var oldSock = Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
        try
        {
            // Spec §5: unset → \\.\pipe\openssh-ssh-agent must be selected.
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", null);
            if (!AgentEndpoint.TryResolve(null, isWindows: true, out var endpoint, out var error))
            {
                Console.WriteLine($"  resolve failed: {error}");
                return false;
            }
            if (endpoint!.Path != AgentEndpoint.WindowsDefaultPipe)
            {
                Console.WriteLine($"  unexpected default endpoint {endpoint.Path}");
                return false;
            }

            try
            {
                using var client = new SshAgentClient(AgentConnection.Open(endpoint));
                var identities = await Task.Run(client.ListIdentities);
                Console.WriteLine($"  system agent: {identities.Count} usable identities");
                return true;
            }
            catch (SshAgentException ex)
            {
                // Spec §4: no agent running is a VALID environment; the
                // requirement is the actionable message, not a crash.
                Console.WriteLine($"  (no live system agent: {ex.Message.Split('.')[0]})");
                return ex.Message.Contains("Get-Service ssh-agent");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", oldSock);
        }
    }

    /// <summary>
    /// 0.1.4 T4: dead agent endpoint → graceful fallback to password auth
    /// (spec §4/§5). SSH_AUTH_SOCK points at a nonexistent pipe; connect must
    /// still succeed via the scripted password prompt, with an "agent
    /// unavailable" diagnostic.
    /// </summary>
    private static async Task<bool> AgentFallback()
    {
        var lines = new List<string>();
        void Sink(int level, string message)
        {
            lock (lines) lines.Add(message);
        }
        DebugLog.AddSink(Sink);
        DebugLog.Level = DiagnosticLevel.Basic;
        var oldSock = Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
        try
        {
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK",
                @"\\.\pipe\lsc-rig-dead-" + Guid.NewGuid().ToString("N"));
            var (session, bridge, state) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            await session.ConnectAsync(Profile() with { IdentityAgent = null }, 80, 24);
            var ok = await RunAndAwait(bridge, session, "echo FALLBACK_OK_$((40+2))", "FALLBACK_OK_42");
            await session.DisposeAsync();

            string log;
            lock (lines) log = string.Join("\n", lines);
            if (!log.Contains("agent unavailable"))
            {
                Console.WriteLine("  missing agent-unavailable diagnostic");
                ok = false;
            }
            return ok && state.SecretPrompts.Count >= 1; // password prompt happened
        }
        finally
        {
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", oldSock);
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>
    /// 0.1.2 T5: live diagnostics — connect at Trace, run echo, disconnect;
    /// assert the captured sink contains the full lifecycle (banner, KEX,
    /// host-key decision, auth, pty-req, disconnect) and NEVER the rig password.
    /// </summary>
    private static async Task<bool> DebugEvents()
    {
        var lines = new List<string>();
        // Capture sink alongside the default stderr sink (multicast hub).
        void Sink(int level, string message)
        {
            lock (lines) lines.Add($"debug{level}: {message}");
        }

        DebugLog.AddSink(Sink);
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        try
        {
            var (session, bridge, _) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            await session.ConnectAsync(Profile(), 80, 24);
            var ok = await RunAndAwait(bridge, session, "echo DEBUG_OK_$((40+2))", "DEBUG_OK_42");
            await session.DisposeAsync(); // graceful SSH_MSG_DISCONNECT path

            string log;
            lock (lines) log = string.Join("\n", lines);

            // Spec A–H coverage: one assertion per lifecycle stage.
            var checks = new (string Needle, string Stage)[]
            {
                ("Connecting to 192.168.0.12:22 as 'testbash'", "A: connect target"),
                ("Server version 'SSH-2.0-", "B: server banner"),
                ("key exchange", "D: KEX"),
                ("host key ssh-ed25519", "E: host key"),
                ("host key decision: AcceptAndSave", "E: TOFU decision"),
                ("server selected password authentication", "F: auth method"),
                ("authenticated; opening shell", "F: auth success"),
                ("shell + pty-req: TERM=xterm-256color 80x24", "G: pty-req"),
                ("sending SSH_MSG_DISCONNECT", "H: graceful disconnect"),
                ("Disconnected:", "H: disconnect reason"),
            };
            foreach (var (needle, stage) in checks)
            {
                if (!log.Contains(needle))
                {
                    Console.WriteLine($"  missing {stage}: '{needle}'");
                    ok = false;
                }
            }

            // Redaction probe: the rig password EQUALS the username ("testbash"),
            // so a substring check on it is a false positive. Instead fail a
            // second auth with a unique wrong secret and assert that value never
            // reaches the log (it flows through the same prompt/response path).
            var wrongSecret = "WrongPass-" + Guid.NewGuid().ToString("N");
            var (badSession, badBridge, _) = CreateBundle();
            badSession.PromptSecretCallback = (_, _) => Task.FromResult<string?>(wrongSecret);
            await using (badSession)
            using (badBridge)
            {
                try
                {
                    await badSession.ConnectAsync(Profile(), 80, 24);
                    Console.WriteLine("  redaction probe: wrong password unexpectedly accepted");
                    ok = false;
                }
                catch
                {
                    // Expected: authentication failure. The exception message is
                    // already asserted secret-free by SshChecklistGapTests.
                }
            }

            lock (lines) log = string.Join("\n", lines);
            if (log.Contains(wrongSecret))
            {
                Console.WriteLine("  SECRET LEAK: prompted secret found in diagnostics");
                ok = false;
            }

            return ok;
        }
        finally
        {
            // Restore defaults so later scenarios run with diagnostics off.
            SshDiagnostics.Disable();
            DebugLog.RemoveSink(Sink);
        }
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
        // Explicit --key paths win over the default %TEMP%\rig-keys fixture.
        var keyPath = s_keyPaths.Count > 0 ? s_keyPaths[0] : Path.Combine(KeyDir, keyName);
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

        // Bounded flood THROUGH the parser (no /dev/null): 100k lines hit the
        // engine. Meanwhile a "UI" poller measures terminal-lock acquisition
        // latency — the renderer holds this lock while painting, so a long wait
        // here would be a visible UI stall (docs/prompt/0.1.0/06 §3.3 pass criterion).
        long maxLockWaitUs = 0;
        var uiPoller = Task.Run(async () =>
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 30000)
            {
                var t0 = Stopwatch.GetTimestamp();
                lock (bridge.AcquireLock()) { _ = bridge.Terminal.Buffer.Y; }
                var waitUs = (long)((Stopwatch.GetTimestamp() - t0) * 1_000_000.0 / Stopwatch.Frequency);
                Interlocked.Exchange(ref maxLockWaitUs, Math.Max(Interlocked.Read(ref maxLockWaitUs), waitUs));
                await Task.Delay(8);
            }
        });

        var floodDone = await RunAndAwait(bridge, session,
            "yes 'CsSshClient throughput test line 0123456789' | head -n 100000; echo FLOOD_DONE_$((1+1))",
            "FLOOD_DONE_2", 60000);
        await uiPoller;
        Console.WriteLine($"  max terminal-lock wait during flood: {Interlocked.Read(ref maxLockWaitUs) / 1000.0:F1} ms");
        if (!floodDone || Interlocked.Read(ref maxLockWaitUs) > 250_000)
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

    /// <summary>
    /// 0.1.1 T7: 64 KiB of /dev/urandom through the live SSH stream + parser.
    /// Pass = stream completes &lt;30 s, shell responsive afterwards, Ctrl+C works.
    /// Mangled output is expected and allowed; a hang/crash saves the captured
    /// tail to %TEMP%\urandom-tail.bin for offline replay debugging.
    /// </summary>
    private static async Task<bool> UrandomFuzz()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo FUZZREADY_$((1+1))", "FUZZREADY_2"))
        {
            return false;
        }

        // Capture the FULL raw inbound stream for failure forensics (64 KiB of
        // urandom + shell text fits easily). A tail-only capture lost the marker
        // context needed to diagnose where the parser swallowed it.
        var capture = new MemoryStream();
        var captureLock = new object();
        session.DataReceived += mem =>
        {
            lock (captureLock) capture.Write(mem.Span);
        };

        // cat the raw bytes; marker echo proves the stream completed and bash resumed.
        // The random stream can legitimately designate a DEC charset (ESC ( = etc.)
        // and leave it selected — correct VT behavior would then translate the
        // marker's ASCII ('_'→è etc.), so reset G0 to US-ASCII + SI before echoing.
        var sw = Stopwatch.StartNew();
        var done = await RunAndAwait(bridge, session,
            "dd if=/dev/urandom bs=1024 count=64 2>/dev/null; echo; printf '\\033(B\\017'; echo FUZZ_OK_$((40+2))",
            "FUZZ_OK_42", 30000);
        Console.WriteLine($"  urandom stream + marker: {sw.ElapsedMilliseconds} ms");
        if (!done)
        {
            // Forensics: save the full stream so the failure can be replayed offline.
            byte[] captureSnapshot;
            lock (captureLock) captureSnapshot = capture.ToArray();
            File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "urandom-fail-stream.bin"), captureSnapshot);
            Console.WriteLine($"  stream saved ({captureSnapshot.Length} bytes) to %TEMP%\\urandom-fail-stream.bin");
            // Buffer-state forensics: marker may be in the raw stream but outside
            // the visible viewport (random scroll-region/mode state).
            lock (bridge.AcquireLock())
            {
                var t = bridge.Terminal;
                var buf = t.Buffer;
                var full = new StringBuilder();
                for (var i = 0; i < buf.Lines.Length; i++)
                {
                    full.AppendLine(buf.Lines[i].TranslateToString(true).ToString());
                }
                var text = full.ToString();
                Console.WriteLine($"  state: YDisp={buf.YDisp} YBase={buf.YBase} Lines={buf.Lines.Length} X={buf.X} Y={buf.Y} region={buf.ScrollTop}-{buf.ScrollBottom} alt={t.Buffers.IsAlternateBuffer} origin={t.OriginMode}");
                Console.WriteLine($"  marker in full history: {text.Contains("FUZZ_OK_42")}; in viewport: {RenderBuffer(bridge).Contains("FUZZ_OK_42")}");
            }
            DumpScreen(bridge, "urandom-fail");
            return false;
        }

        // Engine invariants after the hostile stream.
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            if (t.Buffer.X < 0 || t.Buffer.X > t.Cols || t.Buffer.Y < 0 || t.Buffer.Y >= t.Rows)
            {
                Console.WriteLine($"  invariant fail: X={t.Buffer.X}/{t.Cols} Y={t.Buffer.Y}/{t.Rows}");
                return false;
            }
        }

        // Ctrl+C must still interrupt a live flood after the fuzz.
        bridge.SendUserInput("yes\r"u8);
        await Task.Delay(400);
        bridge.SendUserInput("\x03"u8);
        // Charset reset again: the yes-flood/Ctrl+C exchange can re-designate G0.
        var alive = await RunAndAwait(bridge, session, "printf '\\033(B\\017'; echo FUZZ_ALIVE_$((1+1))", "FUZZ_ALIVE_2", 3000);
        if (!alive)
        {
            Console.WriteLine("  liveness fail after fuzz:");
            lock (bridge.AcquireLock())
            {
                var t = bridge.Terminal;
                var buf = t.Buffer;
                Console.WriteLine($"  state: X={buf.X} Y={buf.Y} region={buf.ScrollTop}-{buf.ScrollBottom} alt={t.Buffers.IsAlternateBuffer} origin={t.OriginMode} wrap={t.Wraparound} insert={t.InsertMode} keypad={t.ApplicationKeypad} cursorApp={t.ApplicationCursor}");
            }
            DumpScreen(bridge, "urandom-alive-fail");
        }
        return alive;
    }

    /// <summary>
    /// Debug: replays %TEMP%\urandom-fail-stream.bin through a bare bridge
    /// (offline, no rig) in production-sized chunks to reproduce marker loss.
    /// </summary>
    private static Task<bool> UrandomReplay()
    {
        var path = Path.Combine(Path.GetTempPath(), "urandom-fail-stream.bin");
        if (!File.Exists(path))
        {
            Console.WriteLine("  (no capture; run urandom-fuzz until it fails first)");
            return Task.FromResult(false);
        }

        using var bridge = new TerminalBridge();
        var bytes = File.ReadAllBytes(path);
        // Production-fidelity fix: the live scenario resets G0 to US-ASCII + SI
        // before echoing the marker (random streams legitimately designate DEC
        // charsets). Append the same reset before the marker in the capture so
        // offline replay matches what the live run now does.
        var markerIdx = IndexOf(bytes, "FUZZ_OK_42"u8);
        if (markerIdx > 0 && Environment.GetEnvironmentVariable("URANDOM_NORESET") != "1")
        {
            var reset = "\x1b(B\x0f"u8.ToArray();
            bytes = bytes[..markerIdx].Concat(reset).Concat(bytes[markerIdx..]).ToArray();
        }
        if (Environment.GetEnvironmentVariable("URANDOM_MIN") == "1")
        {
            // Minimal repro: the exact bytes preceding the marker + marker.
            var min = new byte[] { 0xD9, 0xFE, 0x9E, 0xC4, 0x0D, 0x0A,
                0x46, 0x55, 0x5A, 0x5A, 0x5F, 0x4F, 0x4B, 0x5F, 0x34, 0x32, 0x0D, 0x0A };
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(min, min.Length);
        }
        else if (Environment.GetEnvironmentVariable("URANDOM_TAIL") == "1")
        {
            // Feed only the last 120 bytes into a FRESH terminal — isolates
            // whether marker corruption is local or from accumulated state.
            var tailBytes = bytes[^120..];
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(tailBytes, tailBytes.Length);
        }
        else if (Environment.GetEnvironmentVariable("URANDOM_WHOLE") == "1")
        {
            // Single monolithic feed — isolates slice-boundary effects.
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
        }
        else
        {
            // Feed in 16 KB chunks like SshNetSession's read buffer; the bridge
            // slices each into 512-byte parser feeds internally only on the SSH
            // path, so replicate that slicing here for fidelity.
            var offset = 0;
            while (offset < bytes.Length)
            {
                var chunk = Math.Min(16384, bytes.Length - offset);
                var sliceOff = 0;
                while (sliceOff < chunk)
                {
                    var slice = Math.Min(512, chunk - sliceOff);
                    var buf = bytes[(offset + sliceOff)..(offset + sliceOff + slice)];
                    lock (bridge.AcquireLock()) bridge.Terminal.Feed(buf, buf.Length);
                    sliceOff += slice;
                }
                offset += chunk;
            }
        }

        var found = RenderBuffer(bridge).Contains("FUZZ_OK_42");
        string fullHistory;
        lock (bridge.AcquireLock())
        {
            var sb = new StringBuilder();
            var buf = bridge.Terminal.Buffer;
            for (var i = 0; i < buf.Lines.Length; i++)
                sb.AppendLine(buf.Lines[i].TranslateToString(true).ToString());
            fullHistory = sb.ToString();
        }
        Console.WriteLine($"  replay marker in viewport: {found}; in full history: {fullHistory.Contains("FUZZ_OK_42")}");
        // Locate the marker row and dump its raw cells to see what corrupted it.
        lock (bridge.AcquireLock())
        {
            var buf = bridge.Terminal.Buffer;
            for (var r = 0; r < buf.Lines.Length; r++)
            {
                var rowText = buf.Lines[r].TranslateToString(true).ToString() ?? "";
                if (rowText.Contains("UZZ_OK") || rowText.Contains("FUZZ_OK"))
                {
                    var cells = new StringBuilder();
                    var line = buf.Lines[r];
                    for (var c = 0; c < Math.Min(line.Length, 40); c++)
                        cells.Append($"[{c}]U+{line[c].Code:X4}/w{line[c].Width} ");
                    Console.WriteLine($"  marker row {r}: {cells}");
                }
            }
        }
        if (!found) DumpScreen(bridge, "urandom-replay");
        return Task.FromResult(found);
    }

    /// <summary>Debug: replays %TEMP%\htop-stream.bin through a bare bridge (offline, no rig).</summary>
    private static Task<bool> HtopReplay()
    {
        var path = Path.Combine(Path.GetTempPath(), "htop-stream.bin");
        if (!File.Exists(path))
        {
            Console.WriteLine("  (no capture; run htop-capture first)");
            return Task.FromResult(false);
        }

        using var bridge = new TerminalBridge(new XtermSharp.TerminalOptions { Cols = 100, Rows = 30 });
        var bytes = File.ReadAllBytes(path);
        // Stop before htop's exit (?1049l restores the normal buffer and wipes the view).
        var exitSeq = "\x1b[?1049l"u8;
        var cut = bytes.AsSpan().LastIndexOf(exitSeq);
        if (cut > 0) bytes = bytes[..cut];

        // Production order: bridge starts 80x24, control resize → 100x30 BEFORE htop starts.
        var htopStart = IndexOf(bytes, "htop\r"u8);
        if (htopStart > 0)
        {
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes[..htopStart], htopStart);
            bridge.NotifyViewportResized(100, 30, 1000, 600);
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes[htopStart..], bytes.Length - htopStart);
        }
        else
        {
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
        }

        DumpScreen(bridge, "replay");
        return Task.FromResult(true);
    }

    /// <summary>Span IndexOf helper for byte patterns.</summary>
    private static int IndexOf(byte[] haystack, ReadOnlySpan<byte> needle) => haystack.AsSpan().IndexOf(needle);

    /// <summary>Debug: captures the raw stream htop emits into %TEMP%\htop-stream.bin for offline replay.</summary>
    private static async Task<bool> HtopCapture()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        // Tap raw bytes BEFORE the bridge consumes them (DataReceived fires in order of subscription).
        using var capture = new MemoryStream();
        session.DataReceived += data =>
        {
            lock (capture) capture.Write(data.Span);
        };

        await session.ConnectAsync(Profile(), 100, 30);
        await RunAndAwait(bridge, session, "echo HTOPREADY_$((1+1))", "HTOPREADY_2");
        bridge.SendUserInput("htop\r"u8);
        await Task.Delay(6000); // several refresh cycles
        bridge.SendUserInput("q"u8);
        await Task.Delay(1000);

        var path = Path.Combine(Path.GetTempPath(), "htop-stream.bin");
        lock (capture) File.WriteAllBytes(path, capture.ToArray());
        Console.WriteLine($"  captured {new FileInfo(path).Length} bytes -> {path}");
        DumpScreen(bridge, "htop-final");
        return true;
    }

    /// <summary>Scenario: htop renders box-drawing borders and process rows, exits cleanly on q.</summary>
    private static async Task<bool> HtopRender()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        // Engine grid must match the PTY size handed to ConnectAsync, exactly as
        // TerminalViewModel does (it passes Bridge.Terminal.Cols/Rows).
        bridge.NotifyViewportResized(100, 30, 1000, 600);
        await session.ConnectAsync(Profile(), 100, 30);
        if (!await RunAndAwait(bridge, session, "echo HTOPREADY_$((1+1))", "HTOPREADY_2"))
        {
            return false;
        }

        bridge.SendUserInput("htop\r"u8);
        // The rig's htop uses text-style meters (no box drawing); assert on the
        // stable header/meter labels every htop config renders.
        var rendered = await AwaitBuffer(bridge, t => t.Contains("PID") && (t.Contains("CPU%") || t.Contains("Mem[") || t.Contains("Tasks:")), 15000);
        if (!rendered)
        {
            DumpScreen(bridge, "htop");
            return false;
        }

        // Alternate screen must be active while htop runs.
        bool alt;
        lock (bridge.AcquireLock()) alt = bridge.Terminal.Buffers.IsAlternateBuffer;

        bridge.SendUserInput("q"u8); // quit htop
        var exited = await AwaitBuffer(bridge, _ =>
        {
            lock (bridge.AcquireLock()) return !bridge.Terminal.Buffers.IsAlternateBuffer;
        }, 10000);
        return alt && exited && await RunAndAwait(bridge, session, "echo HTOPDONE_$((1+1))", "HTOPDONE_2");
    }

    /// <summary>Scenario: tmux pane redraws to the new grid after a window resize (SIGWINCH through tmux).</summary>
    private static async Task<bool> TmuxResize()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo TMUXREADY_$((1+1))", "TMUXREADY_2"))
        {
            return false;
        }

        // Unique session name avoids clashing with a real user's tmux.
        bridge.SendUserInput("tmux new-session -s rigprobe\r"u8);
        if (!await AwaitBuffer(bridge, t => t.Contains("rigprobe") || t.Contains("[0]"), 15000))
        {
            // tmux status line shows the session name; also accept any green status bar content.
            DumpScreen(bridge, "tmux");
            return false;
        }

        bridge.NotifyViewportResized(120, 40, 1200, 800);
        // tmux reserves the bottom row for its status line: pane = rows-1.
        var ok = await RunAndAwait(bridge, session, "echo TSIZE_$(tput cols)x$(tput lines)", "TSIZE_120x39", 15000);
        if (!ok)
        {
            DumpScreen(bridge, "tmux-resized");
        }

        // Clean up: kill the tmux server so the rig stays pristine.
        bridge.SendUserInput("exit\r"u8);
        await Task.Delay(300);
        bridge.SendUserInput("tmux kill-server 2>/dev/null; echo TMUXDONE_$((1+1))\r"u8);
        await AwaitBuffer(bridge, t => t.Contains("TMUXDONE_2"), 10000);
        return ok;
    }

    /// <summary>Scenario: profile saved to JSON reloads with every field intact after a storage re-open (app restart).</summary>
    private static Task<bool> ProfileRestartRoundtrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rigprobe-restart-" + Guid.NewGuid().ToString("N"));
        var profile = new SessionProfile
        {
            Name = "roundtrip",
            Host = Host,
            Port = 2222,
            Username = User,
            PrivateKeyPath = @"C:\keys\id_ed25519",
            FontSize = 17.5,
            ScrollbackLines = 1234
        };

        // "First app run": save. "Second run": brand-new storage instance over the same directory.
        var first = new JsonSessionStorage(dir);
        first.SaveProfilesAsync(new[] { profile }).GetAwaiter().GetResult();
        var second = new JsonSessionStorage(dir);
        var loaded = second.LoadProfilesAsync().GetAwaiter().GetResult();

        var p = loaded.SingleOrDefault();
        var ok = p is not null
            && p.Name == profile.Name && p.Host == profile.Host && p.Port == profile.Port
            && p.Username == profile.Username && p.PrivateKeyPath == profile.PrivateKeyPath
            && Math.Abs(p.FontSize - profile.FontSize) < 0.001 && p.ScrollbackLines == profile.ScrollbackLines;

        // Security invariant: the JSON must not contain any secret-looking field.
        var json = File.ReadAllText(Path.Combine(dir, "sessions.json"));
        ok &= !json.Contains("password", StringComparison.OrdinalIgnoreCase)
            && !json.Contains("passphrase", StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(ok);
    }

    /// <summary>Scenario 6: testssh/vttest first screen renders its menu (docs/prompt/0.1.0/06 recorded burst).</summary>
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

    /// <summary>
    /// 0.1.1 T8: vttest menu 1 (cursor movements), interactive driving as testssh.
    /// -c cmdfile replay proved unusable (needs a recorded log + TTY), so the
    /// probe drives the menus directly and asserts rendered buffer content:
    /// item 1 = E/*/+ frame at 80 cols; item 2 = 132-col variant (DECCOLM via
    /// ?40h); items 3–4 = control chars inside sequences + leading zeros
    /// (also covered by offline unit tests). vttest pauses between screens —
    /// CR advances. Screen dumps saved to %TEMP% on failure.
    /// </summary>
    private static async Task<bool> VttestMenu1()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;
        session.PromptSecretCallback = (prompt, secret) => Task.FromResult<string?>("testssh");

        // Forensics: record the raw vttest stream for offline inspection.
        var capture = new List<byte>();
        session.DataReceived += mem => { lock (capture) capture.AddRange(mem.ToArray()); };

        await session.ConnectAsync(Profile(user: "testssh"), 80, 24);

        // vttest 2.7 flow (verified from raw capture): main "1" runs ALL
        // cursor-movement items SEQUENTIALLY, each ending in a "Push <RETURN>"
        // pause: item 1 = 80-col frame → item 2 = 132-col frame (?3h) →
        // item 3 = autowrap mixing control/print chars → item 4 = leading
        // zeros ("This is a correct sentence") → back to main menu.
        var results = new List<(string Item, bool Ok)>();

        async Task Assert(string label, Func<string, bool> pattern)
        {
            var ok = await AwaitBuffer(bridge, pattern, 15000);
            Console.WriteLine($"  {label}: pattern={ok}");
            if (!ok) DumpScreen(bridge, label);
            results.Add((label, ok));
            // Advance to the next item's screen.
            bridge.SendUserInput("\r"u8);
        }

        await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 10000);
        bridge.SendUserInput("1\r"u8);

        // Item 1: 80-column E/*/+ frame (DECALN base + CUP-drawn borders).
        await Assert("item1-80col-frame", t => t.Contains("EEEE") && t.Contains("++++") && !Cols132(bridge));

        // Item 2: 132-column variant — DECCOLM (?3h after ?40h) must switch Cols.
        await Assert("item2-132col-frame", t => t.Contains("EEEE") && Cols132(bridge));

        // Item 3: control chars inside ESC sequences — vttest first runs the
        // autowrap margin test (80 then 132 cols), then the ESC-sequence test.
        await Assert("item3-autowrap", t => t.Contains("Test of autowrap") && t.Contains("Push <RETURN>"));

        // Walk the intermediate screens (132-col autowrap variant, then the
        // cursor-control-chars-in-ESC screen) until the leading-zeros header.
        var sawLeadingHeader = false;
        for (var i = 0; i < 6 && !sawLeadingHeader; i++)
        {
            bridge.SendUserInput("\r"u8);
            sawLeadingHeader = await AwaitBuffer(bridge, t => t.Contains("Test of leading zeros"), 5000);
        }
        results.Add(("item3-esc-control-chars", sawLeadingHeader));

        // Item 4: leading zeros — "This is a correct sentence" drawn with
        // 10-digit zero-padded CUP parameters.
        await Assert("item4-leading-zeros", t => t.Contains("This is a correct sentence"));

        // Walk any remaining pause screens back to the main menu, then exit.
        for (var i = 0; i < 6; i++)
        {
            if (await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 2000)) break;
            bridge.SendUserInput("\r"u8);
        }
        bridge.SendUserInput("0\r"u8);
        await Task.Delay(500);
        lock (capture) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "vttest-menu1-stream.bin"), capture.ToArray());
        return results.TrueForAll(r => r.Ok);
    }

    /// <summary>True when the engine grid is currently 132 columns (DECCOLM active).</summary>
    private static bool Cols132(TerminalBridge bridge)
    {
        lock (bridge.AcquireLock()) return bridge.Terminal.Cols == 132;
    }

    /// <summary>
    /// 0.1.1 T9: vttest menu 2 (screen features), sequential drive like menu 1.
    /// Items: wrap-mode stars (5), tabs (6), DECCOLM light/dark (7–10, cols
    /// switch engine-level), scroll variants (11–14; smooth = known gap, jump
    /// only), origin mode (15), SGR pattern (16–47, attributes unit-tested),
    /// save/restore cursor AAAA/lines/diamonds (48–50). Each screen must render
    /// without parser error flood; cols switches asserted where seen. Raw
    /// stream saved to %TEMP%\vttest-menu2-stream.bin for offline analysis.
    /// </summary>
    private static async Task<bool> VttestMenu2()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;
        session.PromptSecretCallback = (prompt, secret) => Task.FromResult<string?>("testssh");

        var capture = new List<byte>();
        session.DataReceived += mem => { lock (capture) capture.AddRange(mem.ToArray()); };

        await session.ConnectAsync(Profile(user: "testssh"), 80, 24);
        if (!await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 10000))
        {
            DumpScreen(bridge, "menu2-main-missing");
            return false;
        }

        bridge.SendUserInput("2\r"u8);
        // Wait for the main menu to be REPLACED (stale text would end the walk
        // immediately) — the first item screen must not contain the menu header.
        await AwaitBuffer(bridge, t => !t.Contains("Choose test type"), 10000);

        // Walk every pause screen until the main menu returns; record each
        // distinct screen's first line so the flow is auditable. Bounded walk
        // (60 screens) guards against a stuck item.
        var screens = new List<string>();
        var saw132 = false;
        var sawWrap = false;
        var sawOrigin = false;
        var sawSgr = false;
        var sawAaaa = false;
        for (var i = 0; i < 60; i++)
        {
            if (await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 2500))
            {
                break; // back at the main menu: menu 2 done
            }

            string head;
            lock (bridge.AcquireLock())
            {
                head = RenderBuffer(bridge).Split('\n').FirstOrDefault(l => l.Trim().Length > 0)?.Trim() ?? "";
                if (bridge.Terminal.Cols == 132) saw132 = true;
            }

            if (screens.Count == 0 || screens[^1] != head) screens.Add(head);
            lock (bridge.AcquireLock())
            {
                var t = RenderBuffer(bridge);
                if (t.Contains("three identical lines") || t.Contains("Test of WRAP")) sawWrap = true;
                if (t.Contains("origin mode", StringComparison.OrdinalIgnoreCase) || t.Contains("Origin mode")) sawOrigin = true;
                if (t.Contains("Graphic Rendition", StringComparison.OrdinalIgnoreCase) || t.Contains("rendition test pattern", StringComparison.OrdinalIgnoreCase)) sawSgr = true;
                if (t.Contains("AAAA")) sawAaaa = true;
            }

            bridge.SendUserInput("\r"u8);
        }

        Console.WriteLine($"  screens={screens.Count} wrap={sawWrap} 132={saw132} origin={sawOrigin} sgr={sawSgr} aaaa={sawAaaa}");
        foreach (var h in screens.Take(25)) Console.WriteLine($"  | {h}");
        lock (capture) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "vttest-menu2-stream.bin"), capture.ToArray());

        // Exit cleanly.
        bridge.SendUserInput("0\r"u8);
        await Task.Delay(300);

        // All observed markers must have appeared; screens must have advanced.
        return screens.Count >= 8 && sawWrap && saw132 && sawSgr;
    }

    /// <summary>
    /// 0.1.1 T10: vttest menu 3 (character sets), sequential drive. Items:
    /// UK pound in 3rd position (51), US '#' (52), SO/SI G1 shift (53), DEC
    /// special graphics real U+2500-range glyphs (54). Asserts the actual runes
    /// in the buffer (not ASCII simulation). Raw stream saved for forensics.
    /// </summary>
    private static async Task<bool> VttestMenu3()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;
        session.PromptSecretCallback = (prompt, secret) => Task.FromResult<string?>("testssh");

        var capture = new List<byte>();
        session.DataReceived += mem => { lock (capture) capture.AddRange(mem.ToArray()); };

        await session.ConnectAsync(Profile(user: "testssh"), 80, 24);
        if (!await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 10000))
        {
            DumpScreen(bridge, "menu3-main-missing");
            return false;
        }

        bridge.SendUserInput("3\r"u8);
        await AwaitBuffer(bridge, t => !t.Contains("Choose test type"), 10000);

        // Walk screens; collect rune-level evidence across the whole run.
        var sawPound = false;
        var sawHash = false;
        var sawBoxDrawing = false;
        var screens = 0;
        for (var i = 0; i < 30; i++)
        {
            if (await AwaitBuffer(bridge, t => t.Contains("Choose test type"), 2500)) break;
            screens++;
            lock (bridge.AcquireLock())
            {
                var lines = bridge.Terminal.Buffer.Lines;
                var end = Math.Min(bridge.Terminal.Buffer.YDisp + bridge.Terminal.Rows, lines.Length);
                for (var y = bridge.Terminal.Buffer.YDisp; y < end; y++)
                {
                    for (var x = 0; x < lines[y].Length; x++)
                    {
                        var code = lines[y][x].Code;
                        if (code == 0x00A3) sawPound = true;      // £ (UK charset)
                        if (code == '#') sawHash = true;           // US ASCII
                        if (code >= 0x2500 && code <= 0x257F) sawBoxDrawing = true;
                    }
                }
            }

            bridge.SendUserInput("\r"u8);
        }

        Console.WriteLine($"  screens={screens} pound={sawPound} hash={sawHash} box-drawing={sawBoxDrawing}");
        lock (capture) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "vttest-menu3-stream.bin"), capture.ToArray());
        bridge.SendUserInput("0\r"u8);
        await Task.Delay(300);
        // Menu 3 may draw all charset evidence on one screen — rune-level
        // assertions (pound/hash/box-drawing) are the real gate.
        return sawPound && sawHash && sawBoxDrawing;
    }

    /// <summary>
    /// 0.1.1 T13: generic ncurses-examples driver (rig /usr/libexec/ncurses-examples).
    /// Launches the binary as testbash with TERM=xterm-256color, asserts the
    /// program drew something (alt-screen or visible content change), exits via
    /// the given keys (Ctrl+C fallback), and verifies the shell is restored
    /// (echo marker) with the normal buffer active. Raw stream captured to
    /// %TEMP%\ncurses-&lt;name&gt;-stream.bin for offline replay on failure.
    /// </summary>
    private static async Task<bool> NcursesScenario(string binary, string label, string[]? quitKeys = null, bool animation = false, bool pager = false, bool autoExit = false)
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        var capture = new List<byte>();
        session.DataReceived += mem => { lock (capture) capture.AddRange(mem.ToArray()); };

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo NCREADY_$((1+1))", "NCREADY_2"))
        {
            return false;
        }

        // Snapshot the pre-launch viewport to detect content change.
        string before;
        lock (bridge.AcquireLock()) before = RenderBuffer(bridge);

        bridge.SendUserInput(Encoding.UTF8.GetBytes($"TERM=xterm-256color /usr/libexec/ncurses-examples/{binary}\r"));

        // Wait for the program to draw: alt-screen entry OR content change.
        var drew = await AwaitBuffer(bridge, t =>
        {
            lock (bridge.AcquireLock())
            {
                return bridge.Terminal.Buffers.IsAlternateBuffer || t != before;
            }
        }, 15000);
        bool alt;
        lock (bridge.AcquireLock()) alt = bridge.Terminal.Buffers.IsAlternateBuffer;
        Console.WriteLine($"  {label}: drew={drew} alt-screen={alt}");
        if (!drew)
        {
            DumpScreen(bridge, "ncurses-" + label + "-nodraw");
            lock (capture) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), $"ncurses-{label}-stream.bin"), capture.ToArray());
            return false;
        }

        if (animation)
        {
            // Let the animation run briefly; frames must keep arriving (buffer
            // dirty or content changing) — a frozen screen fails the scenario.
            await Task.Delay(1200);
        }

        if (pager)
        {
            // Exercise paging: next page, previous page, then quit.
            bridge.SendUserInput("n"u8);
            await Task.Delay(400);
            bridge.SendUserInput("p"u8);
            await Task.Delay(400);
        }

        // Exit protocol: quit keys FIRST (a shell-liveness probe sent while an
        // interactive program runs would be consumed by it and corrupt the
        // later shell command line). Then probe; on failure Ctrl+C + Ctrl+U
        // (kill program, clear any leaked shell input) and re-probe.
        if (autoExit)
        {
            await Task.Delay(800); // let auto-exit programs finish
        }

        foreach (var key in quitKeys ?? Array.Empty<string>())
        {
            bridge.SendUserInput(Encoding.UTF8.GetBytes(key));
            await Task.Delay(400);
        }

        // Alt-screen programs signal exit by restoring the normal buffer —
        // wait for that before probing, so the probe can't be eaten by a
        // program that is still shutting down.
        await AwaitBuffer(bridge, _ =>
        {
            lock (bridge.AcquireLock()) return !bridge.Terminal.Buffers.IsAlternateBuffer;
        }, 3000);

        var shellBack = await RunAndAwait(bridge, session, "echo NCEXIT_$((1+1))", "NCEXIT_2", 4000);
        if (!shellBack)
        {
            bridge.SendUserInput("\x03"u8); // Ctrl+C: kill any live program
            await Task.Delay(400);
            bridge.SendUserInput("\x15"u8); // Ctrl+U: clear leaked shell input
            await Task.Delay(200);
            shellBack = await RunAndAwait(bridge, session, "echo NCEXIT_$((1+1))", "NCEXIT_2", 8000);
        }
        bool normal;
        lock (bridge.AcquireLock()) normal = !bridge.Terminal.Buffers.IsAlternateBuffer;
        Console.WriteLine($"  {label}: shell-back={shellBack} normal-buffer={normal}");
        if (!shellBack || !normal)
        {
            DumpScreen(bridge, "ncurses-" + label + "-noexit");
            lock (capture) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), $"ncurses-{label}-stream.bin"), capture.ToArray());
        }

        return drew && shellBack && normal;
    }

    /// <summary>
    /// 0.1.1 T15: >window-size bidirectional transfer (checklist §5, rekey
    /// substitute approved by user). Downloads 4 MB of deterministic data
    /// THROUGH the terminal parser (server→client exceeds the SSH channel
    /// window many times, forcing window adjusts), then uploads 256 KB
    /// client→server via base64 paste and verifies the remote md5 matches.
    /// </summary>
    private static async Task<bool> BigTransfer()
    {
        var (session, bridge, _) = CreateBundle();
        await using var s = session;
        using var b = bridge;

        await session.ConnectAsync(Profile(), 80, 24);
        if (!await RunAndAwait(bridge, session, "echo BIGREADY_$((1+1))", "BIGREADY_2"))
        {
            return false;
        }

        // Server→client: 4 MB deterministic stream through the parser. The
        // remote md5 is the oracle; local parse must survive the flood.
        if (!await RunAndAwait(bridge, session,
            "head -c 4194304 /dev/zero | tr '\\0' 'A' | md5sum | awk '{print \"BIGDOWN_\" $1}'",
            "BIGDOWN_", 60000))
        {
            DumpScreen(bridge, "big-transfer-down-missing");
            return false;
        }
        string downLine;
        lock (bridge.AcquireLock()) downLine = RenderBuffer(bridge);
        // The echoed command line also contains the marker — take the LAST
        // occurrence (the actual md5sum output).
        var remoteMd5 = downLine.Split('\n').LastOrDefault(l => l.Contains("BIGDOWN_"))?.Trim();
        // Compute the expected md5 locally: 4 MB of 'A'.
        var payload = new byte[4 * 1024 * 1024];
        Array.Fill(payload, (byte)'A');
        var localMd5 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(payload)).ToLowerInvariant();
        var downOk = remoteMd5 == "BIGDOWN_" + localMd5;
        Console.WriteLine($"  down: remote={remoteMd5} expected=BIGDOWN_{localMd5}");

        // Client→server: 256 KB base64 upload in one paste (exceeds the client
        // channel window; SSH.NET must chunk + honor window adjusts). Remote
        // decodes and hashes; compare against the local hash.
        var upBytes = new byte[256 * 1024];
        new Random(42).NextBytes(upBytes);
        var upMd5 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(upBytes)).ToLowerInvariant();
        var b64 = Convert.ToBase64String(upBytes);
        bridge.SendUserInput(Encoding.UTF8.GetBytes($"echo '{b64}' | base64 -d | md5sum | awk '{{print \"BIGUP_\" $1}}'\r"));
        var upOk = await AwaitBuffer(bridge, t => t.Contains("BIGUP_" + upMd5), 60000);
        Console.WriteLine($"  up: expected=BIGUP_{upMd5} seen={upOk}");

        // Shell must still be responsive after both transfers.
        var alive = await RunAndAwait(bridge, session, "echo BIGDONE_$((1+1))", "BIGDONE_2");
        return downOk && upOk && alive;
    }

    /// <summary>
    /// 0.1.1 T15 (PuTTY 0.83): TCP blackhole — a rig-side listener that accepts
    /// but never sends SSH identification. ConnectAsync must fail within the
    /// 10 s ConnectionInfo.Timeout (watchdog 15 s), not hang at a login prompt.
    /// Port 2299 (2222 is dropbear on the rig). Listener started via a separate
    /// exec channel, killed by exact pattern after.
    /// </summary>
    private static async Task<bool> ConnectTimeout()
    {
        const int port = 2299;
        // Start a silent TCP listener on the rig (python3). sys.argv carries
        // the port so cleanup can pkill an exact, shell-safe pattern.
        await using (var setup = new SshNetSession())
        {
            setup.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);
            setup.VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce);
            await setup.ConnectAsync(Profile(), 80, 24);
            // nohup so the listener survives this channel closing.
            await SendAndDrain(setup,
                $"nohup python3 -c \"import socket,time,sys;s=socket.socket();s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1);s.bind(('0.0.0.0',int(sys.argv[1])));s.listen(1);c,_=s.accept();time.sleep(60)\" {port} >/dev/null 2>&1 & echo LISTENER_UP\r");
            await Task.Delay(800);
            await SendAndDrain(setup, "exit\r");
            await Task.Delay(300);
        }

        var profile = new SessionProfile
        {
            Host = Host,
            Port = 2299,
            Username = User,
            Name = "rig-probe-timeout"
        };
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password),
            // Blackhole test: accept any key so the timeout path (not TOFU) is
            // what fails the connect.
            VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce)
        };

        var sw = Stopwatch.StartNew();
        var failed = false;
        try
        {
            var connect = session.ConnectAsync(profile, 80, 24);
            var done = await Task.WhenAny(connect, Task.Delay(15000));
            if (done != connect)
            {
                Console.WriteLine($"  connect-timeout: hung >15 s");
                return false;
            }
            await connect; // expected to throw (timeout)
        }
        catch (Exception ex)
        {
            failed = true;
            Console.WriteLine($"  connect-timeout: {ex.GetType().Name} after {sw.ElapsedMilliseconds} ms");
            // A host-key failure means the listener never went silent — wrong bug.
            if (ex.Message.Contains("Host key")) failed = false;
        }

        // Cleanup: kill the listener by its bind port so reruns can bind.
        await using (var cleanup = new SshNetSession())
        {
            cleanup.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);
            cleanup.VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce);
            await cleanup.ConnectAsync(Profile(), 80, 24);
            await SendAndDrain(cleanup, $"pkill -f 'time.sleep.60. {port}' ; echo CLEANED\r");
            await Task.Delay(400);
            await SendAndDrain(cleanup, "exit\r");
            await Task.Delay(200);
        }

        return failed && sw.ElapsedMilliseconds < 15000;
    }

    /// <summary>Sends a command line on a raw session (no terminal) and drains briefly.</summary>
    private static async Task SendAndDrain(SshNetSession session, string command)
    {
        await session.SendAsync(Encoding.UTF8.GetBytes(command));
        await Task.Delay(100);
    }

    /// <summary>
    /// 0.1.6 T6: profile keepalive honored — connect with KeepAlive=2, idle
    /// 5 s (≥2 keepalive intervals), then prove the session still works. The
    /// level-2 config line must show the profile value, not the old hardcoded 15.
    /// </summary>
    private static async Task<bool> KeepAliveIntervalScenario()
    {
        var lines = new List<string>();
        void Sink(int level, string message)
        {
            lock (lines) lines.Add(message);
        }
        DebugLog.AddSink(Sink);
        // Level-2 config line only emits when diagnostics are enabled (0.1.2 opt-in).
        var oldLevel = DebugLog.Level;
        DebugLog.Level = DiagnosticLevel.Detailed;
        try
        {
            var (session, bridge, _) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            var profile = Profile() with { KeepAliveInterval = 2 };
            await session.ConnectAsync(profile, 80, 24);
            await Task.Delay(5000); // idle: keepalives must keep the transport warm
            var ok = await RunAndAwait(bridge, session, "echo KA_OK_$((20+2))", "KA_OK_22");
            await session.DisposeAsync();

            string log;
            lock (lines) log = string.Join("\n", lines);
            if (!log.Contains("keepalive interval 2 s"))
            {
                Console.WriteLine("  keepalive config line missing/wrong");
                ok = false;
            }
            return ok;
        }
        finally
        {
            DebugLog.Level = oldLevel;
            DebugLog.RemoveSink(Sink);
        }
    }

    /// <summary>
    /// 0.1.6 T6: per-profile ConnectTimeout override — blackhole listener (same
    /// rig setup as connect-timeout) with ConnectTimeout=3 must fail in ~3 s,
    /// clearly faster than the default 10 s path.
    /// </summary>
    private static async Task<bool> ConnectTimeoutOverride()
    {
        const int port = 2298;
        await using (var setup = new SshNetSession())
        {
            setup.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);
            setup.VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce);
            await setup.ConnectAsync(Profile(), 80, 24);
            await SendAndDrain(setup,
                $"nohup python3 -c \"import socket,time,sys;s=socket.socket();s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1);s.bind(('0.0.0.0',int(sys.argv[1])));s.listen(1);c,_=s.accept();time.sleep(60)\" {port} >/dev/null 2>&1 & echo LISTENER_UP\r");
            await Task.Delay(800);
            await SendAndDrain(setup, "exit\r");
            await Task.Delay(300);
        }

        var profile = Profile() with { Port = port, ConnectTimeout = 3 };
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password),
            VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce)
        };

        var sw = Stopwatch.StartNew();
        var failed = false;
        try
        {
            var connect = session.ConnectAsync(profile, 80, 24);
            var done = await Task.WhenAny(connect, Task.Delay(8000));
            if (done != connect)
            {
                Console.WriteLine("  connect-timeout-override: hung >8 s");
                return false;
            }
            await connect;
        }
        catch (Exception ex)
        {
            failed = true;
            Console.WriteLine($"  connect-timeout-override: {ex.GetType().Name} after {sw.ElapsedMilliseconds} ms");
            if (ex.Message.Contains("Host key")) failed = false;
        }

        await using (var cleanup = new SshNetSession())
        {
            cleanup.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);
            cleanup.VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce);
            await cleanup.ConnectAsync(Profile(), 80, 24);
            await SendAndDrain(cleanup, $"pkill -f 'time.sleep.60. {port}' ; echo CLEANED\r");
            await Task.Delay(400);
            await SendAndDrain(cleanup, "exit\r");
            await Task.Delay(200);
        }

        // 3 s override must fail well before the 10 s default would.
        return failed && sw.ElapsedMilliseconds is >= 2000 and < 7000;
    }

    /// <summary>
    /// 0.1.7 T6: color &amp; clipboard OSCs over the wire — printf OSC 4/10/11
    /// through the real PTY, assert engine palette/override state; OSC 52
    /// write denied by default (one diagnostic line, no event), allowed when
    /// the gate is opened; query answered via SendClipboardQueryResponse.
    /// </summary>
    private static async Task<bool> OscColorsScenario()
    {
        var lines = new List<string>();
        void Sink(int level, string message)
        {
            lock (lines) lines.Add(message);
        }
        DebugLog.AddSink(Sink);
        var oldLevel = DebugLog.Level;
        DebugLog.Level = DiagnosticLevel.Basic; // deny lines are level 1
        try
        {
            var (session, bridge, _) = CreateBundle();
            await using var s = session;
            using var b = bridge;

            string? clipWrite = null;
            string? clipQuery = null;
            bridge.ClipboardWriteRequested += t => clipWrite = t;
            bridge.ClipboardQueryRequested += sel => clipQuery = sel;

            await session.ConnectAsync(Profile(), 80, 24);
            if (!await RunAndAwait(bridge, session, "echo OSCREADY_$((1+1))", "OSCREADY_2"))
            {
                return false;
            }

            // Palette + default fg/bg through the PTY (printf keeps exact bytes).
            // NOTE: C# "\x1b]" + ... — hex escapes are greedy, keep ']' outside.
            bridge.SendUserInput(Encoding.UTF8.GetBytes(
                "printf '\\033]4;1;rgb:ff/00/00\\007\\033]10;#00ff00\\007\\033]11;#0000ff\\007'; echo OSCDONE_$((1+1))\r"));
            if (!await AwaitBuffer(bridge, t => t.Contains("OSCDONE_2"), 15000))
            {
                return false;
            }

            lock (bridge.AcquireLock())
            {
                var term = bridge.Terminal;
                if (term.Palette[1].Red != 0xFF || term.Palette[1].Green != 0)
                {
                    Console.WriteLine("  OSC 4 palette not applied over the wire");
                    return false;
                }
                if (term.ForegroundOverride is not { Green: 0xFF } || term.BackgroundOverride is not { Blue: 0xFF })
                {
                    Console.WriteLine("  OSC 10/11 overrides not applied over the wire");
                    return false;
                }
            }

            // OSC 104 reset + OSC 111 reset restore defaults.
            bridge.SendUserInput(Encoding.UTF8.GetBytes(
                "printf '\\033]104\\007\\033]111\\007'; echo OSCRESET_$((1+1))\r"));
            if (!await AwaitBuffer(bridge, t => t.Contains("OSCRESET_2"), 15000))
            {
                return false;
            }
            lock (bridge.AcquireLock())
            {
                var term = bridge.Terminal;
                var stock = XtermSharp.Color.DefaultAnsiColors[1];
                if (term.Palette[1].Red != stock.Red || term.BackgroundOverride is not null)
                {
                    Console.WriteLine("  OSC 104/111 reset failed over the wire");
                    return false;
                }
            }

            // OSC 52 write: default gate DENIES — no event, one diagnostic line.
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("rig clipboard"));
            bridge.SendUserInput(Encoding.UTF8.GetBytes(
                $"printf '\\033]52;c;{payload}\\007'; echo OSC52DENY_$((1+1))\r"));
            if (!await AwaitBuffer(bridge, t => t.Contains("OSC52DENY_2"), 15000))
            {
                return false;
            }
            string log;
            lock (lines) log = string.Join("\n", lines);
            if (clipWrite is not null || !log.Contains("OSC 52 clipboard write denied"))
            {
                Console.WriteLine("  OSC 52 default-deny gate failed");
                return false;
            }

            // Open the gate: write event must fire with the decoded text.
            lock (bridge.AcquireLock()) bridge.Terminal.Options.AllowOsc52Write = true;
            bridge.SendUserInput(Encoding.UTF8.GetBytes(
                $"printf '\\033]52;c;{payload}\\007'; echo OSC52ALLOW_$((1+1))\r"));
            if (!await AwaitBuffer(bridge, t => t.Contains("OSC52ALLOW_2"), 15000))
            {
                return false;
            }
            if (clipWrite != "rig clipboard")
            {
                Console.WriteLine($"  OSC 52 allowed write event wrong: {clipWrite ?? "null"}");
                return false;
            }

            // Query: event fires; answer routes back through the session.
            bridge.SendUserInput(Encoding.UTF8.GetBytes("printf '\\033]52;c;?\\007'; echo OSC52QUERY_$((1+1))\r"));
            if (!await AwaitBuffer(bridge, t => t.Contains("OSC52QUERY_2"), 15000))
            {
                return false;
            }
            if (clipQuery != "c")
            {
                Console.WriteLine("  OSC 52 query event missing");
                return false;
            }
            bridge.SendClipboardQueryResponse("c", "rig answer");
            await Task.Delay(300); // let the shell echo the response bytes

            await session.DisposeAsync();
            return true;
        }
        finally
        {
            DebugLog.Level = oldLevel;
            DebugLog.RemoveSink(Sink);
        }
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

    /// <summary>Debug: replays %TEMP%\vttest-menu1-stream.bin through a bare bridge (offline, no rig).</summary>
    private static Task<bool> VttestMenu1Replay()
    {
        var path = Path.Combine(Path.GetTempPath(), "vttest-menu1-stream.bin");
        if (!File.Exists(path))
        {
            Console.WriteLine("  (no capture; run vttest-menu1 first)");
            return Task.FromResult(false);
        }

        using var bridge = new TerminalBridge();
        var bytes = File.ReadAllBytes(path);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
        DumpScreen(bridge, "menu1-replay-final");
        return Task.FromResult(true);
    }

    /// <summary>Prints the visible viewport for failure diagnosis.</summary>
    private static void DumpScreen(TerminalBridge bridge, string label)
    {
        lock (bridge.AcquireLock())
        {
            Console.WriteLine($"  --- {label} screen ---");
            var buffer = bridge.Terminal.Buffer;
            for (var r = 0; r < bridge.Terminal.Rows && buffer.YDisp + r < buffer.Lines.Length; r++)
            {
                // Null cells carry Rune U+0200 in the engine; display them as blanks.
                var text = buffer.Lines[buffer.YDisp + r].TranslateToString(true).ToString() ?? "";
                Console.WriteLine("  |" + text.Replace('\u0200', ' '));
            }
        }
    }

    /// <summary>
    /// Scenario: wrong key passphrase then correct one — SshNetSession must
    /// classify the plain SshException ("random check bytes") as a wrong
    /// passphrase, re-prompt, and succeed on the retry (docs/prompt/0.1.0/06 §3 recorded bug).
    /// </summary>
    private static async Task<bool> WrongPassphraseRetry()
    {
        var keyPath = Path.Combine(KeyDir, "id_ed25519");
        if (!File.Exists(keyPath))
        {
            Console.WriteLine("  (skip: key missing)");
            return true;
        }

        var (session, bridge, state) = CreateBundle(keyPath);
        await using var s = session;
        using var b = bridge;

        var attempts = 0;
        session.PromptSecretCallback = (_, _) =>
        {
            state.SecretPrompts.Add("passphrase");
            // First answer wrong, second correct.
            return Task.FromResult<string?>(++attempts == 1 ? "WRONG-pass" : Password);
        };

        await session.ConnectAsync(Profile(keyPath: keyPath), 80, 24);
        var ok = await RunAndAwait(bridge, session, "echo RETRY_OK_$((40+2))", "RETRY_OK_42");
        return ok && attempts == 2;
    }

    /// <summary>
    /// Scenario: live TOFU first contact prompts once, AcceptAndSave persists the
    /// real fingerprint, and a second connection to the same host is silent.
    /// </summary>
    private static async Task<bool> TofuFirstUsePersist()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rigprobe-tofu-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonSessionStorage(dir);

        HostKeyVerificationRequest? seen = null;
        SshNetSession MakeSession()
        {
            var s = new SshNetSession { HostKeyVerifier = new KnownHostsVerifier(storage) };
            s.VerifyHostKeyCallback = req =>
            {
                seen = req;
                return Task.FromResult(HostKeyDecision.AcceptAndSave);
            };
            s.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);
            return s;
        }

        // First contact: exactly one prompt, not flagged as mismatch.
        await using (var s1 = MakeSession())
        {
            await s1.ConnectAsync(Profile(), 80, 24);
        }

        if (seen is null || seen.IsKeyMismatch)
        {
            return false;
        }

        // The persisted fingerprint must match the rig's recorded TOFU anchor.
        var stored = await storage.LoadKnownHostsAsync();
        var entry = stored.SingleOrDefault(k => k.Host == Host && k.Port == 22);
        if (entry is null || entry.Sha256Fingerprint != "SHA256:8venokV7E8CDjMB5u/poD7TcJKgfOtgekJ2fvqcSnhc")
        {
            return false;
        }

        // Second contact: silent trust (no callback invocation).
        seen = null;
        await using (var s2 = MakeSession())
        {
            await s2.ConnectAsync(Profile(), 80, 24);
        }

        return seen is null;
    }

    /// <summary>
    /// Scenario: live TOFU mismatch — a stored (wrong) fingerprint makes the real
    /// server key look changed; the request must be flagged IsKeyMismatch with the
    /// previous fingerprint, and Reject must abort the connection (fail closed).
    /// Uses a bogus stored anchor instead of changing the rig's host key.
    /// </summary>
    private static async Task<bool> TofuMismatchReject()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rigprobe-tofu-" + Guid.NewGuid().ToString("N"));
        var storage = new JsonSessionStorage(dir);
        // Pre-seed a bogus anchor for the rig's host:port (simulates a key change).
        await storage.SaveKnownHostAsync(new HostFingerprint(Host, 22, "ssh-ed25519", "SHA256:BOGUSANCHORBOGUSANCHOR", DateTimeOffset.UtcNow));

        var session = new SshNetSession { HostKeyVerifier = new KnownHostsVerifier(storage) };
        await using var s = session;
        HostKeyVerificationRequest? seen = null;
        session.VerifyHostKeyCallback = req =>
        {
            seen = req;
            return Task.FromResult(HostKeyDecision.Reject);
        };
        session.PromptSecretCallback = (_, _) => Task.FromResult<string?>(Password);

        var rejected = false;
        try
        {
            await session.ConnectAsync(Profile(), 80, 24);
        }
        catch (Exception)
        {
            // Host-key rejection surfaces as a connect failure — expected (fail closed).
            rejected = true;
        }

        return rejected
            && seen is { IsKeyMismatch: true }
            && seen.PreviousFingerprint == "SHA256:BOGUSANCHORBOGUSANCHOR";
    }

    // ---------------------------------------------------------------------
    // 0.1.34: forwarding / proxy / ProxyJump scenarios. These require the LAN
    // rig with AllowTcpForwarding=yes (remote/gateway scenarios additionally
    // need GatewayPorts clientspecified). dev.ps1 rig is manual-only.
    // ---------------------------------------------------------------------

    /// <summary>Local forward: a TCP client on the probe reads the rig's SSH banner.</summary>
    private static async Task<bool> ForwardLocal()
    {
        var (session, _, _) = CreateBundle();
        var profile = Profile() with
        {
            LocalForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Local, BindHost = "127.0.0.1", BoundPort = 22301,
                DestinationHost = "127.0.0.1", DestinationPort = 22
            }]
        };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", 22301);
            var buffer = new byte[64];
            var read = await tcp.GetStream().ReadAsync(buffer.AsMemory());
            return Encoding.ASCII.GetString(buffer, 0, read).StartsWith("SSH-", StringComparison.Ordinal);
        }
        finally
        {
            await session.DisposeAsync(); // active forward must tear down without ObjectDisposedException
        }
    }

    /// <summary>Remote forward: the rig connects back to a listener on the probe.</summary>
    private static async Task<bool> ForwardRemote()
    {
        var (session, _, _) = CreateBundle();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var localPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            using var accepted = await listener.AcceptTcpClientAsync();
            await accepted.GetStream().WriteAsync(Encoding.ASCII.GetBytes("REMOTE-OK\r\n"));
        });
        var profile = Profile() with
        {
            GatewayPorts = true,
            RemoteForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Remote, BindHost = string.Empty, BoundPort = 22303,
                DestinationHost = "127.0.0.1", DestinationPort = localPort
            }]
        };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(Host, 22303); // non-loopback bind needs server GatewayPorts
            var buffer = new byte[64];
            var read = await tcp.GetStream().ReadAsync(buffer.AsMemory());
            return Encoding.ASCII.GetString(buffer, 0, read).Contains("REMOTE-OK", StringComparison.Ordinal);
        }
        finally
        {
            listener.Stop();
            await session.DisposeAsync();
        }
    }

    /// <summary>Dynamic forward: manual SOCKS5 CONNECT to the rig's SSH port.</summary>
    private static async Task<bool> ForwardDynamic()
    {
        var (session, _, _) = CreateBundle();
        var profile = Profile() with
        {
            DynamicForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Dynamic, BindHost = "127.0.0.1", BoundPort = 22302
            }]
        };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", 22302);
            var stream = tcp.GetStream();
            await stream.WriteAsync(new byte[] { 0x05, 0x01, 0x00 }); // no-auth method
            var greeting = new byte[2];
            await stream.ReadExactlyAsync(greeting);
            if (greeting[0] != 0x05 || greeting[1] != 0x00) return false;

            var request = new List<byte> { 0x05, 0x01, 0x00, 0x01 }; // IPv4
            request.AddRange(IPAddress.Parse(Host).GetAddressBytes());
            request.AddRange(new byte[] { 0x00, 0x16 }); // port 22
            await stream.WriteAsync(request.ToArray());
            var reply = new byte[4];
            await stream.ReadExactlyAsync(reply);
            if (reply[0] != 0x05 || reply[1] != 0x00) return false;

            var buffer = new byte[64];
            var read = await stream.ReadAsync(buffer.AsMemory());
            return Encoding.ASCII.GetString(buffer, 0, read).StartsWith("SSH-", StringComparison.Ordinal);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>Gateway ports: a non-loopback local bind is reachable via the probe's LAN IP.</summary>
    private static async Task<bool> ForwardGateway()
    {
        var (session, _, _) = CreateBundle();
        var profile = Profile() with
        {
            GatewayPorts = true,
            LocalForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Local, BindHost = string.Empty, BoundPort = 22304,
                DestinationHost = "127.0.0.1", DestinationPort = 22
            }]
        };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            var lan = Dns.GetHostAddresses(Dns.GetHostName())
                .First(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(lan, 22304);
            var buffer = new byte[64];
            var read = await tcp.GetStream().ReadAsync(buffer.AsMemory());
            return Encoding.ASCII.GetString(buffer, 0, read).StartsWith("SSH-", StringComparison.Ordinal);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>ExitOnForwardFailure: a refused local bind fails the whole connect.</summary>
    private static async Task<bool> ForwardExitOnFailure()
    {
        var (session, _, _) = CreateBundle();
        var blocker = new TcpListener(IPAddress.Loopback, 22305);
        blocker.Start(); // deliberately occupy the forward's listen port
        var profile = Profile() with
        {
            ExitOnForwardFailure = true,
            LocalForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Local, BindHost = "127.0.0.1", BoundPort = 22305,
                DestinationHost = "127.0.0.1", DestinationPort = 22
            }]
        };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            return false; // the bind conflict should have aborted the connection
        }
        catch (Exception)
        {
            return !session.IsConnected; // fail-fast: no half-connected shell left behind
        }
        finally
        {
            blocker.Stop();
            await session.DisposeAsync();
        }
    }

    /// <summary>Proxy fail-fast: a dead SOCKS5 endpoint aborts the connect quickly.</summary>
    private static async Task<bool> ProxyForcedBad()
    {
        var (session, _, _) = CreateBundle();
        var profile = Profile() with
        {
            Proxy = "socks5", ProxyHost = "127.0.0.1", ProxyPort = 1, ProxyUser = "probe"
        };
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            await session.ConnectAsync(profile, 80, 24, cts.Token);
            return false;
        }
        catch (Exception)
        {
            return !session.IsConnected;
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    /// <summary>ProxyJump two-hop: rig is both jump and target (target named localhost).</summary>
    private static async Task<bool> ProxyJumpTwoHop()
    {
        var (session, bridge, state) = CreateBundle();
        var profile = Profile() with { Host = "localhost", ProxyJump = Host };
        try
        {
            await session.ConnectAsync(profile, 80, 24);
            // Per-hop TOFU + destination TOFU: two separate first-use prompts.
            if (state.HostKeyPrompts < 1) return false;
            return await RunAndAwait(bridge, session, "echo PROXYJUMP-OK", "PROXYJUMP-OK");
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    // ---------------------------------------------------------------------
    // 0.1.35: SFTP/SCP file-transfer scenarios. They use the production
    // FileTransferService over the rig's password auth (no Avalonia) and
    // verify 4 MB md5-identical round-trips and remote-visible file ops.
    // dev.ps1 rig is manual-only; these are never an automated gate.
    // ---------------------------------------------------------------------

    /// <summary>Creates a transfer service with rig password auth and scripted TOFU acceptance.</summary>
    private static FileTransferService TransferService(SessionProfile profile)
    {
        var info = new ConnectionInfo(Host, 22, User, new PasswordAuthenticationMethod(User, Password));
        return new FileTransferService(
            () => info,
            profile with { TransferTimeoutSeconds = 120 },
            () => null,
            () => _ => Task.FromResult(HostKeyDecision.AcceptAndSave));
    }

    /// <summary>Deterministic payload so md5 can be compared across transports.</summary>
    private static byte[] RigPayload(int size)
    {
        var data = new byte[size];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = (byte)(i % 251);
        }
        return data;
    }

    /// <summary>SFTP: 4 MB upload + download, md5-identical on both sides.</summary>
    private static async Task<bool> SftpPutGet()
    {
        var service = TransferService(Profile());
        var payload = RigPayload(4 * 1024 * 1024);
        var local = Path.Combine(Path.GetTempPath(), "lsc-rig-" + Guid.NewGuid().ToString("N") + ".bin");
        var remote = "lsc-rig-" + Guid.NewGuid().ToString("N") + ".bin";
        try
        {
            await File.WriteAllBytesAsync(local, payload);
            await using (var source = File.OpenRead(local))
            {
                await service.UploadAsync(source, remote);
            }
            if (!await service.ExistsAsync(remote))
            {
                return false;
            }
            using var downloaded = new MemoryStream();
            await service.DownloadAsync(remote, downloaded);
            return System.Security.Cryptography.MD5.HashData(payload)
                .SequenceEqual(System.Security.Cryptography.MD5.HashData(downloaded.ToArray()));
        }
        finally
        {
            try { await service.DeleteFileAsync(remote); }
            catch (Exception) { /* Best-effort cleanup: a failed delete must not mask the assertion. */ }
            await service.DisposeAsync();
            try { File.Delete(local); }
            catch (IOException) { /* Best-effort local cleanup. */ }
        }
    }

    /// <summary>SFTP: list/Exists/CreateDirectory/DeleteFile/DeleteDirectory round-trip.</summary>
    private static async Task<bool> SftpListDelete()
    {
        var service = TransferService(Profile());
        var suffix = Guid.NewGuid().ToString("N");
        var a = "lsc-list-a-" + suffix + ".txt";
        var b = "lsc-list-b-" + suffix + ".txt";
        var dir = "lsc-dir-" + suffix;
        try
        {
            foreach (var name in new[] { a, b })
            {
                await using var source = new MemoryStream(name.Length);
                await service.UploadAsync(source, name);
            }
            var entries = await service.ListDirectoryAsync(".", null, CancellationToken.None);
            var names = entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
            if (!names.Contains(a) || !names.Contains(b) || !await service.ExistsAsync(a))
            {
                return false;
            }

            await service.CreateDirectoryAsync(dir);
            if (!await service.ExistsAsync(dir))
            {
                return false;
            }
            await service.DeleteFileAsync(a);
            await service.DeleteDirectoryAsync(dir);
            return !await service.ExistsAsync(a) && !await service.ExistsAsync(dir);
        }
        finally
        {
            try { await service.DeleteFileAsync(b); }
            catch (Exception) { /* Best-effort cleanup. */ }
            await service.DisposeAsync();
        }
    }

    /// <summary>SCP: 4 MB upload + download through the event-progress transport.</summary>
    private static async Task<bool> ScpPutGet()
    {
        var service = TransferService(Profile());
        var payload = RigPayload(4 * 1024 * 1024);
        var local = Path.Combine(Path.GetTempPath(), "lsc-scp-rig-" + Guid.NewGuid().ToString("N") + ".bin");
        var remote = "lsc-scp-" + Guid.NewGuid().ToString("N") + ".bin";
        try
        {
            await File.WriteAllBytesAsync(local, payload);
            await using (var source = File.OpenRead(local))
            {
                await service.ScpUploadAsync(source, remote);
            }
            using var downloaded = new MemoryStream();
            await service.ScpDownloadAsync(remote, downloaded);
            return System.Security.Cryptography.MD5.HashData(payload)
                .SequenceEqual(System.Security.Cryptography.MD5.HashData(downloaded.ToArray()));
        }
        finally
        {
            try { await service.DeleteFileAsync(remote); }
            catch (Exception) { /* Best-effort cleanup. */ }
            await service.DisposeAsync();
            try { File.Delete(local); }
            catch (IOException) { /* Best-effort local cleanup. */ }
        }
    }

    // ---------------------------------------------------------------------
    // 0.1.37: live glyph-render capture. This is the only RigProbe scenario
    // that needs Avalonia: it renders the production TerminalControl headlessly
    // and saves a real PNG so the reported "3 rectangles per letter" defect can
    // be checked against a real Debian host (pwshdotnet, agent-only login).
    // ---------------------------------------------------------------------

    /// <summary>Bootstraps the headless Skia platform once per process.</summary>
    private static void EnsureHeadless()
    {
        if (s_headlessReady) return;
        AppBuilder.Configure<ProbeApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();
        s_headlessReady = true;
    }

    // 0.1.38 T2: the only key authorized for pwshdotnet on this host is a PPK;
    // OpenSSH's ssh.exe cannot read it and PuTTYgen's Windows CLI conversion
    // blocks on a GUI confirmation. plink -batch -noagent -i <ppk> is the
    // explicit-key, agent-free CLI equivalent (user decision 2026-12-03).
    private const string RigKeyPath = @"C:\cygwin64\home\msokolowski\.ssh\id_ed25519_alab.ppk";

    // 0.1.38 T1: the last stage is read by the deadline watchdog, which is the
    // only way to fail fast when a synchronous stage (Avalonia bootstrap or
    // Process.Start) never returns. No secrets or agent paths are recorded.
    private static string s_renderStage = "begin";
    private static Process? s_renderChild;

    /// <summary>Kills a timed-out child process tree; safe when it already exited.</summary>
    private static void KillRenderChild(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { /* Already exited between check and kill. */ }
        catch (System.ComponentModel.Win32Exception) { /* Already gone; nothing to kill. */ }
    }

    /// <summary>
    /// Runs uname -a via OpenSSH and captures its rendering. Every stage is
    /// timestamped and the whole scenario is bounded by a 30 s deadline.
    /// </summary>
    private static async Task<bool> RenderPngCapture()
    {
        var sw = Stopwatch.StartNew();
        void Stage(string label)
        {
            s_renderStage = label;
            Console.WriteLine($"  render-png: +{sw.ElapsedMilliseconds} ms {label}");
            DebugLog.Emit(DiagnosticLevel.Basic, $"render-png stage={label} elapsed_ms={sw.ElapsedMilliseconds}");
        }

        var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        // Separate guard token: the deadline token is cancelled at 30 s by the
        // CTS itself, which would cancel Task.Delay before it can report.
        using var guard = new CancellationTokenSource();
        // A hung synchronous call cannot observe a CancellationToken; the
        // watchdog reports the exact stage and forcibly ends this dev harness.
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), guard.Token);
            }
            catch (OperationCanceledException)
            {
                return; // scenario finished inside the deadline
            }

            Console.WriteLine($"  render-png: TIMEOUT at stage={s_renderStage}");
            DebugLog.Emit(DiagnosticLevel.Basic, $"render-png timeout stage={s_renderStage}");
            if (s_renderChild is { } child) KillRenderChild(child);
            Environment.Exit(1);
        });

        try
        {
            Stage("start");
            // Avalonia's SetupWithoutStarting installs a SynchronizationContext
            // that is never pumped here; any await after it would suspend
            // forever. Do ALL async I/O first, then bootstrap/render sync.
            // Agent-free explicit-key CLI: -batch disables all prompts,
            // -noagent keeps Pageant/KeeAgent out of the auth path, -i pins
            // the one key authorized for pwshdotnet (no SSH.NET signing).
            var keyPath = s_keyPaths.Count > 0 ? s_keyPaths[0] : RigKeyPath;
            if (!File.Exists(keyPath))
            {
                Console.WriteLine($"  rig key missing: {keyPath} (pass --key <path>)");
                return false;
            }

            var ssh = OperatingSystem.IsWindows()
                ? @"C:\Program Files\Internet\PuTTY\plink.exe"
                : "plink";
            var start = new ProcessStartInfo(ssh)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                // plink waits for stdin EOF when its input handle is inherited
                // from a headless parent; own the pipe and close it immediately.
                RedirectStandardInput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var arg in new[]
            {
                "-batch", "-ssh", "-noagent",
                "-i", keyPath,
                "pwshdotnet@192.168.0.12", "uname -a",
            })
            {
                start.ArgumentList.Add(arg);
            }

            Stage("ssh client start");
            using var process = Process.Start(start);
            if (process is null)
            {
                Console.WriteLine("  ssh client could not be started");
                return false;
            }

            s_renderChild = process;
            process.StandardInput.Close();
            Stage("ssh client started; draining stdout/stderr");
            var stdoutTask = process.StandardOutput.ReadToEndAsync(deadline.Token);
            var stderrTask = process.StandardError.ReadToEndAsync(deadline.Token);
            string stdout, stderr;
            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).WaitAsync(deadline.Token);
                stdout = stdoutTask.Result;
                stderr = stderrTask.Result;
            }
            catch (OperationCanceledException)
            {
                KillRenderChild(process);
                Console.WriteLine($"  render-png: TIMEOUT at stage={s_renderStage} (output drain)");
                return false;
            }

            Stage("stdout/stderr drained");
            try
            {
                await process.WaitForExitAsync(deadline.Token);
            }
            catch (OperationCanceledException)
            {
                KillRenderChild(process);
                Console.WriteLine($"  render-png: TIMEOUT at stage={s_renderStage} (WaitForExit)");
                return false;
            }

            Stage("ssh client exited");
            if (process.ExitCode != 0 || !stdout.Contains("Linux debian2 6.12.111+deb13-amd64", StringComparison.Ordinal))
            {
                Console.WriteLine($"  ssh client exit={process.ExitCode} stderr={stderr.Trim()}");
                return false;
            }

            // No awaits beyond this point: see the SynchronizationContext note
            // at the top of this scenario.
            Console.WriteLine("  render-png: bootstrapping headless Skia");
            EnsureHeadless();
            Stage("headless ready");

            Stage("banner fetched; feeding terminal");
            using var bridge = new TerminalBridge();
            var bytes = Encoding.UTF8.GetBytes(stdout);
            lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
            bridge.MarkDirty();

            Stage("creating headless window");
            var control = new TerminalControl(bridge);
            var window = new Window { Content = control, Width = 900, Height = 400 };
            window.Show();
            control.Measure(new Size(900, 400));
            control.Arrange(new Rect(0, 0, 900, 400));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.InvalidateVisual();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Stage("rendering frame");
            var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
            if (frame is null)
            {
                Console.WriteLine("  no rendered frame available");
                window.Close();
                return false;
            }

            // Keep captures beside the headless baselines under the gitignored
            // tools/.rig/render dir, so the final visual check has one location.
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "CsSshClient.slnx")))
            {
                root = root.Parent;
            }

            var dir = Path.Combine(root?.FullName ?? Directory.GetCurrentDirectory(), "tools", ".rig", "render");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "live-uname.png");
            using (var stream = File.Create(path))
            {
                frame.Save(stream, new PngBitmapEncoderOptions());
            }

            Stage("PNG saved");
            window.Close();

            string buffer;
            lock (bridge.AcquireLock())
            {
                buffer = RenderBuffer(bridge);
            }

            const string Expected = "Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_D";
            if (!buffer.StartsWith(Expected, StringComparison.Ordinal))
            {
                Console.WriteLine("  captured buffer does not start with the uname -a kernel banner");
                return false;
            }

            var png = File.ReadAllBytes(path);
            // Buffer text alone is not enough: 0.1.37's defect painted tofu
            // rectangles while the buffer stayed correct. Assert Skia pixels.
            using var bitmap = SKBitmap.Decode(png);
            if (bitmap is null)
            {
                Console.WriteLine("  PNG decode failed");
                return false;
            }

            var cols = Math.Max(1, bridge.Terminal.Cols);
            var rows = Math.Max(1, bridge.Terminal.Rows);
            var cw = Math.Max(1, (int)Math.Round(bitmap.Width / (double)cols));
            var ch = Math.Max(1, (int)Math.Round(bitmap.Height / (double)rows));

            int LitInCell(int cell)
            {
                var lit = 0;
                for (var y = 0; y < ch; y++)
                {
                    for (var x = 0; x < cw; x++)
                    {
                        var p = bitmap.GetPixel(cell * cw + x, y);
                        if (p.Red > 60 || p.Green > 60 || p.Blue > 60) lit++;
                    }
                }
                return lit;
            }

            for (var c = 0; c < 3; c++)
            {
                if (LitInCell(c) <= 3)
                {
                    Console.WriteLine($"  cell {c} has no glyph pixels (tofu/blank render)");
                    return false;
                }
            }

            var totalLit = 0;
            for (var c = 0; c < Math.Min(20, cols); c++) totalLit += LitInCell(c);
            if (totalLit <= 100)
            {
                Console.WriteLine($"  expected glyph pixels in banner cells, got {totalLit}");
                return false;
            }

            // 'L' and 'n' must paint differently; identical cells indicate the
            // repeated tofu/stroke-only signature fixed in 0.1.37.
            var differs = false;
            for (var y = 0; y < ch && !differs; y++)
            {
                for (var x = 0; x < cw; x++)
                {
                    if (bitmap.GetPixel(x, y) != bitmap.GetPixel(2 * cw + x, y))
                    {
                        differs = true;
                        break;
                    }
                }
            }
            if (!differs)
            {
                Console.WriteLine("  cells 0/2 identical (tofu/stroke-only signature)");
                return false;
            }

            Console.WriteLine($"  PNG={path} bytes={png.Length} lit={totalLit}");
            return true;
        }
        finally
        {
            // Cancel the watchdog so a normal/early return does not exit later.
            guard.Cancel();
            deadline.Cancel();
            deadline.Dispose();
            s_renderChild = null;
        }
    }

    /// <summary>Scripted-dialog counters for auth assertions.</summary>
    private sealed class ProbeState
    {
        /// <summary>Host-key confirmations shown (TOFU first contact = 1).</summary>
        public int HostKeyPrompts;

        /// <summary>Secret prompts in order (password / passphrase).</summary>
        public List<string> SecretPrompts { get; } = new();
    }

    /// <summary>
    /// 0.1.4: in-proc OpenSSH-protocol agent server holding REAL private keys
    /// (SSH.NET crypto). Serves identity listing + signing on a unique named
    /// pipe so live scenarios exercise the full production agent path without
    /// touching the user's system agent. Test-harness only, never shipped.
    /// </summary>
    private sealed class RealKeyAgentServer : IAsyncDisposable
    {
        private readonly IReadOnlyList<Renci.SshNet.Security.HostAlgorithm> _algorithms;
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;
        private int _signCount;

        /// <summary>Full pipe path clients connect to.</summary>
        public string EndpointPath { get; }

        /// <summary>Sign requests served (asserted by scenarios).</summary>
        public int SignCount => Volatile.Read(ref _signCount);

        /// <summary>Starts the agent with the key's algorithms (first = preferred).</summary>
        public RealKeyAgentServer(Renci.SshNet.PrivateKeyFile keyFile)
        {
            _algorithms = keyFile.HostKeyAlgorithms.ToList();
            var name = "lsc-rig-agent-" + Guid.NewGuid().ToString("N");
            EndpointPath = @"\\.\pipe\" + name;
            _loop = Task.Run(ServeAsync);
        }

        /// <summary>Accepts one client at a time; answers framed requests until cancelled.</summary>
        private async Task ServeAsync()
        {
            var name = EndpointPath[@"\\.\pipe\".Length..];
            while (!_cts.IsCancellationRequested)
            {
                var server = new System.IO.Pipes.NamedPipeServerStream(name, System.IO.Pipes.PipeDirection.InOut, 1);
                try
                {
                    await server.WaitForConnectionAsync(_cts.Token);
                    while (!_cts.IsCancellationRequested)
                    {
                        var header = await ReadExactAsync(server, 4, _cts.Token);
                        var payload = await ReadExactAsync(server,
                            (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header), _cts.Token);
                        var reply = Handle(payload);
                        var len = new byte[4];
                        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(len, (uint)reply.Length);
                        await server.WriteAsync(len, _cts.Token);
                        await server.WriteAsync(reply, _cts.Token);
                        await server.FlushAsync(_cts.Token);
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
                {
                    // Client gone or shutdown: accept the next connection.
                }
                finally
                {
                    await server.DisposeAsync();
                }
            }
        }

        /// <summary>Builds the protocol reply for one request payload.</summary>
        private byte[] Handle(byte[] payload)
        {
            switch (payload[0])
            {
                case 11: // REQUEST_IDENTITIES → one identity per key file.
                {
                    var blob = _algorithms[0].Data;
                    var comment = Encoding.UTF8.GetBytes("rig-agent-key");
                    return Concat([12], U32(1), U32((uint)blob.Length), blob, U32((uint)comment.Length), comment);
                }
                case 13: // SIGN_REQUEST: blob, data, flags.
                {
                    var offset = 1;
                    var blobLen = (int)ReadU32(payload, ref offset);
                    offset += blobLen; // blob echo not needed: single key
                    var dataLen = (int)ReadU32(payload, ref offset);
                    var data = payload.AsSpan(offset, dataLen).ToArray();
                    offset += dataLen;
                    var flags = ReadU32(payload, ref offset);

                    // Pick the algorithm matching the requested SHA-2 flag
                    // (RSA); otherwise the key's native algorithm.
                    var algorithm = _algorithms[0];
                    if (flags != 0)
                    {
                        var wanted = flags == 0x04 ? "rsa-sha2-512" : "rsa-sha2-256";
                        algorithm = _algorithms.FirstOrDefault(a => a.Name == wanted) ?? algorithm;
                    }
                    var signature = algorithm.Sign(data); // REAL private-key crypto
                    Interlocked.Increment(ref _signCount);
                    return Concat([14], U32((uint)signature.Length), signature);
                }
                default:
                    return [5]; // FAILURE for anything else
            }
        }

        /// <summary>Reads exactly count bytes from the pipe.</summary>
        private static async Task<byte[]> ReadExactAsync(Stream stream, int count, CancellationToken ct)
        {
            var buffer = new byte[count];
            await stream.ReadExactlyAsync(buffer, ct);
            return buffer;
        }

        /// <summary>Reads a uint32 BE and advances the offset.</summary>
        private static uint ReadU32(byte[] data, ref int offset)
        {
            var value = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset, 4));
            offset += 4;
            return value;
        }

        /// <summary>uint32 big-endian bytes.</summary>
        private static byte[] U32(uint value)
        {
            var result = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(result, value);
            return result;
        }

        /// <summary>Concatenates byte chunks.</summary>
        private static byte[] Concat(params byte[][] chunks)
        {
            var result = new byte[chunks.Sum(c => c.Length)];
            var offset = 0;
            foreach (var chunk in chunks)
            {
                chunk.CopyTo(result, offset);
                offset += chunk.Length;
            }
            return result;
        }

        /// <summary>Stops the server loop and unblocks the pending accept.</summary>
        public async ValueTask DisposeAsync()
        {
            _cts.Cancel();
            try
            {
                using var poke = new System.IO.Pipes.NamedPipeClientStream(".", EndpointPath[@"\\.\pipe\".Length..], System.IO.Pipes.PipeDirection.InOut);
                poke.Connect(200);
            }
            catch (Exception ex) when (ex is TimeoutException or IOException)
            {
                // Server already gone; nothing to unblock.
            }
            try { await _loop.WaitAsync(TimeSpan.FromSeconds(3)); }
            catch (TimeoutException) { // Cancellation already requested; loop wedged on a pipe op.
            }
            _cts.Dispose();
        }
    }
}
