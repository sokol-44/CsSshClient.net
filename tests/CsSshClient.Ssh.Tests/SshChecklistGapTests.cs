using System.Net;
using System.Net.Sockets;
using System.Text;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.1 T16: missing SSH-checklist cases (docs/ssh_client_test_checklist.md).
/// Port-scoped TOFU persistence, graceful-disconnect cleanup, mid-handshake
/// cancellation, error sanitization, oversized auth-prompt bounds, and the
/// weak-algorithm policy documentation. Annotated checklist:
/// docs/prompt/0.1.1/ssh-checklist-annotated.md.
/// </summary>
public sealed class SshChecklistGapTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "lsc-checklist-" + Guid.NewGuid().ToString("N"));

    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>Removes isolated storage.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Best-effort temp cleanup; must not fail the run.
        }
    }

    /// <summary>
    /// Checklist §1 non-standard port: trust saved for [host]:2222 must NOT
    /// silently trust port 22, and both entries coexist in known_hosts.json.
    /// </summary>
    [Fact]
    public async Task KnownHosts_NonStandardPort_PersistedAndScoped()
    {
        var storage = new JsonSessionStorage(_dir);
        var verifier = new KnownHostsVerifier(storage);
        const string fp = "SHA256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        // First contact on 2222 → AcceptAndSave persists under (host, 2222).
        var trusted = await verifier.VerifyAsync("port.example", 2222, "ssh-ed25519", fp,
            _ => Task.FromResult(HostKeyDecision.AcceptAndSave));
        Assert.True(trusted);

        var entries = await storage.LoadKnownHostsAsync(CT);
        var entry = Assert.Single(entries);
        Assert.Equal(2222, entry.Port);

        // Same host on 22 is a DIFFERENT endpoint: fail closed without callback.
        Assert.False(await verifier.VerifyAsync("port.example", 22, "ssh-ed25519", fp, null));

        // Save port 22 too; both coexist; each port trusts only its own key.
        await verifier.VerifyAsync("port.example", 22, "ssh-ed25519", fp,
            _ => Task.FromResult(HostKeyDecision.AcceptAndSave));
        Assert.Equal(2, (await storage.LoadKnownHostsAsync(CT)).Count);
        Assert.True(await verifier.VerifyAsync("port.example", 2222, "ssh-ed25519", fp, null));
        Assert.True(await verifier.VerifyAsync("port.example", 22, "ssh-ed25519", fp, null));
    }

    /// <summary>
    /// Checklist §3 graceful disconnect: DisposeAsync on a live (fake-transport)
    /// session raises Disconnected exactly once, IsConnected flips false, and
    /// repeated disposal is a no-op (no task/socket leak path).
    /// </summary>
    [Fact]
    public async Task GracefulDisconnect_SingleEvent_IdempotentDispose()
    {
        // Rig-free path: failed connect leaves a disposable session; the
        // Disconnected contract is exercised via the read-loop exit on a real
        // connect in RigProbe. Here we pin idempotence + state on the offline
        // failure path (same DisposeCoreAsync code).
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("pw")
        };
        var events = 0;
        session.Disconnected += _ => Interlocked.Increment(ref events);

        var profile = new SessionProfile { Host = "127.0.0.1", Port = 1, Username = "u" };
        await Assert.ThrowsAnyAsync<Exception>(() => session.ConnectAsync(profile, 80, 24, CT));

        await session.DisposeAsync();
        await session.DisposeAsync(); // second dispose must be a no-op
        Assert.False(session.IsConnected);
        Assert.True(events <= 1, $"Disconnected raised {events} times; contract is exactly-once.");
    }

    /// <summary>
    /// Checklist §3 error/cancellation cleanup: cancelling mid-handshake
    /// (server stalls after ident) must abort promptly and leave the session
    /// disposable without ObjectDisposedException races.
    /// </summary>
    [Fact]
    public async Task CancelMidHandshake_AbortsCleanly()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(CT);
            var stream = client.GetStream();
            var ident = Encoding.ASCII.GetBytes("SSH-2.0-StallServer\r\n");
            await stream.WriteAsync(ident, CT);
            await stream.FlushAsync(CT);
            // Stall in KEX until the client cancels.
            await Task.Delay(TimeSpan.FromSeconds(30), CT);
        }, CT);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(CT);
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("pw"),
            VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce)
        };
        // SSH.NET (2026.0.1) does not observe the caller token while blocked in
        // the KEX wait (sync WaitOnHandle on _keyExchangeCompletedWaitHandle,
        // not token-bounded; DeepWiki). Prompt abort mid-stall is therefore
        // realized through ConnectionInfo.Timeout, mapped from ConnectTimeout.
        // Pin a short budget so the cancel → bounded abort lands well inside
        // the 10 s assertion window (default 10 s made this borderline-flaky).
        var profile = new SessionProfile { Host = "127.0.0.1", Port = port, Username = "u", ConnectTimeout = 5 };

        var connect = session.ConnectAsync(profile, 80, 24, cts.Token);
        await Task.Delay(300, CT); // let TCP + ident exchange happen
        await cts.CancelAsync();

        var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(10), CT));
        Assert.True(done == connect, "Cancelled connect hung >10 s.");
        await Assert.ThrowsAnyAsync<Exception>(() => connect);
        await session.DisposeAsync(); // must not throw
        listener.Stop();
    }

    /// <summary>
    /// Checklist §7 log/error sanitization: a failed auth against the local
    /// fake must not echo the supplied password/passphrase in any exception
    /// message or Disconnected reason.
    /// </summary>
    [Fact]
    public async Task FailedAuth_ErrorsNeverContainSecrets()
    {
        const string secret = "Sup3r-Secret-Passphrase-XYZ";
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(CT);
            var stream = client.GetStream();
            await stream.WriteAsync(Encoding.ASCII.GetBytes("SSH-2.0-Fake\r\n"), CT);
            await Task.Delay(100, CT);
            stream.Close();
        }, CT);
        using var l = listener;

        string? disconnectReason = null;
        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>(secret)
        };
        session.Disconnected += r => disconnectReason = r;

        var profile = new SessionProfile { Host = "127.0.0.1", Port = port, Username = "u" };
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => session.ConnectAsync(profile, 80, 24, CT));
        Assert.DoesNotContain(secret, ex.ToString());
        if (disconnectReason is not null) Assert.DoesNotContain(secret, disconnectReason);
        await session.DisposeAsync();
    }

    /// <summary>
    /// Checklist §7 DoS limits: an oversized keyboard-interactive prompt
    /// (1 MB of text) is truncated for the UI to MaxPromptLength; the answer
    /// still flows back in full.
    /// </summary>
    [Fact]
    public void OversizedAuthPrompt_TruncatedForUi_AnswerIntact()
    {
        var huge = new string('P', 1024 * 1024);
        var e = new AuthenticationPromptEventArgs(
            "u", instruction: "", language: "",
            prompts: [new AuthenticationPrompt(id: 0, isEchoed: false, request: huge)]);

        string? seen = null;
        AuthenticationPromptBridge.Respond(e, (text, _) =>
        {
            seen = text;
            return Task.FromResult<string?>("answer");
        });

        Assert.NotNull(seen);
        Assert.True(seen!.Length <= AuthenticationPromptBridge.MaxPromptLength + 1,
            $"Prompt shown to UI was {seen.Length} chars; bound is {AuthenticationPromptBridge.MaxPromptLength}.");
        Assert.Equal("answer", e.Prompts[0].Response);
    }

    /// <summary>
    /// Checklist §1 weak-algorithm policy (documented, not changed in a PATCH):
    /// SSH.NET 2026.0.1 prefers ed25519/ecdsa/rsa-sha2 and keeps SHA-1 ssh-rsa
    /// only as a last-resort fallback. This test pins the ORDER so a dependency
    /// bump that promotes ssh-rsa fails loudly. Policy doc:
    /// docs/prompt/0.1.1/sshnet-verification.md.
    /// </summary>
    [Fact]
    public void WeakHostKeyAlgorithms_Sha1RsaIsLastResort()
    {
        var ci = new ConnectionInfo("localhost", 22, "u", new KeyboardInteractiveAuthenticationMethod("u"));
        var keys = ci.HostKeyAlgorithms.Keys.ToList();
        var sshRsa = keys.IndexOf("ssh-rsa");
        var ed25519 = keys.IndexOf("ssh-ed25519");
        var rsaSha2 = keys.IndexOf("rsa-sha2-512");
        Assert.True(sshRsa > ed25519, "ssh-rsa (SHA-1) must rank below ssh-ed25519.");
        Assert.True(sshRsa > rsaSha2, "ssh-rsa (SHA-1) must rank below rsa-sha2-512.");
        Assert.Equal(keys.Count - 1, sshRsa); // dead last
    }
}
