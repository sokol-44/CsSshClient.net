using LightSshClient.Core.Models;
using LightSshClient.Core.Services;
using Renci.SshNet.Common;

namespace LightSshClient.Ssh.Tests;

/// <summary>
/// 0.1.2 T2: lifecycle diagnostics from <see cref="SshNetSession"/>,
/// <see cref="KnownHostsVerifier"/>, <see cref="AuthenticationPromptBridge"/> and
/// <see cref="PromptPasswordAuthenticationMethod"/> (docs/project-prompts/0.1.2-debug.md §2 A–H).
/// Offline paths only (failed connect precedes TCP; TOFU/prompt seams need no
/// server); live banners/KEX arrive via the T3 ILogger bridge + T5 rig scenario.
/// Serialized: <see cref="DebugLog"/> is process-wide static state.
/// </summary>
[Collection("SshDebugLog")]
public sealed class SessionDiagnosticsTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "lsc-diag-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _lines = [];
    private readonly Action<int, string> _sink;

    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>Enables Trace-level capture into an isolated sink per test.</summary>
    public SessionDiagnosticsTests()
    {
        _sink = (_, message) => { lock (_lines) _lines.Add(message); };
        DebugLog.AddSink(_sink);
        DebugLog.Level = DiagnosticLevel.Trace;
    }

    /// <summary>Detaches the sink and restores hub defaults; removes temp keys.</summary>
    public void Dispose()
    {
        DebugLog.RemoveSink(_sink);
        DebugLog.Reset();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { // Best-effort temp cleanup; must not fail the run.
        }
    }

    /// <summary>Snapshot of captured messages (sink appends under a lock).</summary>
    private string Captured()
    {
        lock (_lines) return string.Join("\n", _lines);
    }

    /// <summary>
    /// Spec A/F/H level 1: connect attempt logs target + username, auth method
    /// list at level 2, and the failure reason — all before/around a refused TCP
    /// connect (port 1 on loopback). No secret appears anywhere.
    /// </summary>
    [Fact]
    public async Task FailedConnect_LogsTarget_Methods_Reason()
    {
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("SuperSecret42!")
        };
        // 0.1.4: agent disabled for deterministic offline assertions — the dev
        // machine's live agent would otherwise prepend a publickey method.
        var profile = new SessionProfile { Host = "127.0.0.1", Port = 1, Username = "diaguser", IdentityAgent = "none" };
        await Assert.ThrowsAnyAsync<Exception>(() => session.ConnectAsync(profile, 80, 24, CT));

        var log = Captured();
        Assert.Contains("Connecting to 127.0.0.1:1 as 'diaguser'", log);
        Assert.Contains("auth methods configured: keyboard-interactive, password", log);
        Assert.Contains("keepalive interval 15 s", log);
        Assert.Contains("connect failed:", log);
        Assert.DoesNotContain("SuperSecret42!", log);
    }

    /// <summary>Spec F level 1: an offered identity file is logged by path only.</summary>
    [Fact]
    public async Task KeyProfile_LogsIdentityPath_NeverKeyMaterial()
    {
        var ppk = Path.Combine(AppContext.BaseDirectory, "TestVectors", "ed25519-v3-unencrypted.ppk");
        await using var session = new SshNetSession();
        // 0.1.4: agent disabled — assertions target the keyfile path only.
        var profile = new SessionProfile { Host = "127.0.0.1", Port = 1, Username = "u", PrivateKeyPath = ppk, IdentityAgent = "none" };
        await Assert.ThrowsAnyAsync<Exception>(() => session.ConnectAsync(profile, 80, 24, CT));

        var log = Captured();
        Assert.Contains($"offering identity file {ppk}", log);
        Assert.Contains("auth methods configured: publickey, keyboard-interactive", log);
        // The private-key blob from the vector file must never be logged.
        var keyBody = (await File.ReadAllLinesAsync(ppk, CT))
            .FirstOrDefault(l => !l.Contains(':') && l.Length > 40);
        Assert.NotNull(keyBody);
        Assert.DoesNotContain(keyBody!, log);
    }

    /// <summary>Spec E level 1: known_hosts match outcome includes fingerprint + host:port.</summary>
    [Fact]
    public async Task Tofu_KnownMatch_LogsFingerprintAndTrust()
    {
        var storage = new JsonSessionStorage(_dir);
        var verifier = new KnownHostsVerifier(storage);
        const string fp = "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        await storage.SaveKnownHostAsync(new HostFingerprint("known.example", 2222, "ssh-ed25519", fp, DateTimeOffset.UtcNow), CT);

        Assert.True(await verifier.VerifyAsync("known.example", 2222, "ssh-ed25519", fp, null));

        var log = Captured();
        Assert.Contains("known.example:2222 host key ssh-ed25519", log);
        Assert.Contains(fp, log);
        Assert.Contains("known_hosts match, trusted", log);
    }

    /// <summary>Spec E level 1: first use and mismatch are distinct log lines; decision is logged.</summary>
    [Fact]
    public async Task Tofu_FirstUseAndMismatch_LoggedDistinctly()
    {
        var storage = new JsonSessionStorage(_dir);
        var verifier = new KnownHostsVerifier(storage);
        const string fp = "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        const string other = "SHA256:BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

        // First contact → accept and save.
        await verifier.VerifyAsync("tofu.example", 22, "ssh-ed25519", fp,
            _ => Task.FromResult(HostKeyDecision.AcceptAndSave));
        // Changed key → reject.
        await verifier.VerifyAsync("tofu.example", 22, "ssh-ed25519", other,
            _ => Task.FromResult(HostKeyDecision.Reject));

        var log = Captured();
        Assert.Contains("first use, prompting", log);
        Assert.Contains($"MISMATCH (stored {fp})", log);
        Assert.Contains("host key decision: AcceptAndSave", log);
        Assert.Contains("host key decision: Reject", log);
    }

    /// <summary>Spec E level 1: fail-closed rejection (no decision path) is logged.</summary>
    [Fact]
    public async Task Tofu_NoCallback_LogsRejection()
    {
        var verifier = new KnownHostsVerifier(new JsonSessionStorage(_dir));
        Assert.False(await verifier.VerifyAsync("unknown.example", 22, "ssh-ed25519",
            "SHA256:CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC", null));
        Assert.Contains("unknown, no decision path — rejected", Captured());
    }

    /// <summary>
    /// Spec F level 2: keyboard-interactive prompt text is logged (bounded like
    /// the UI display); the user's response never appears at any level.
    /// </summary>
    [Fact]
    public void KeyboardInteractive_LogsPromptText_NeverResponse()
    {
        var e = new AuthenticationPromptEventArgs(
            "u", instruction: "", language: "",
            prompts: [new AuthenticationPrompt(id: 0, isEchoed: false, request: "Password: ")]);

        AuthenticationPromptBridge.Respond(e, (_, _) => Task.FromResult<string?>("TopSecretOTP99"));

        var log = Captured();
        Assert.Contains("keyboard-interactive: 1 prompt(s): Password:", log);
        Assert.DoesNotContain("TopSecretOTP99", log);
    }

    /// <summary>Spec §7 + level 2: a 1 MB prompt is logged truncated, not in full.</summary>
    [Fact]
    public void OversizedPrompt_LogTruncated()
    {
        var huge = new string('P', 1024 * 1024);
        var e = new AuthenticationPromptEventArgs(
            "u", instruction: "", language: "",
            prompts: [new AuthenticationPrompt(id: 0, isEchoed: false, request: huge)]);

        AuthenticationPromptBridge.Respond(e, (_, _) => Task.FromResult<string?>("answer"));

        var log = Captured();
        Assert.True(log.Length < AuthenticationPromptBridge.MaxPromptLength + 200,
            $"Log line was {log.Length} chars; oversized prompt must be truncated.");
        Assert.Contains("…", log);
    }

    /// <summary>Spec F level 1: password-method cancellation is logged without the secret.</summary>
    [Fact]
    public void PasswordMethod_Cancel_LogsWithoutSecret()
    {
        var method = new PromptPasswordAuthenticationMethod("u", (_, _) => Task.FromResult<string?>(null));
        // Authenticate(session) prompts before touching the session, so null is
        // safe on the cancel path: the throw happens before any session use.
        Assert.Throws<SshAuthenticationException>(() => method.Authenticate(null!));

        var log = Captured();
        Assert.Contains("server selected password authentication for 'u'", log);
        Assert.Contains("password prompt cancelled by user", log);
    }

    /// <summary>Off (default) emits nothing from the same code paths.</summary>
    [Fact]
    public async Task LevelOff_EmitsNothing()
    {
        DebugLog.Level = DiagnosticLevel.Off;
        await using var session = new SshNetSession();
        var profile = new SessionProfile { Host = "127.0.0.1", Port = 1, Username = "u" };
        await Assert.ThrowsAnyAsync<Exception>(() => session.ConnectAsync(profile, 80, 24, CT));
        Assert.Empty(Captured());
    }
}

/// <summary>Serializes Ssh tests that mutate the process-wide DebugLog hub.</summary>
[CollectionDefinition("SshDebugLog", DisableParallelization = true)]
public sealed class SshDebugLogCollection;

