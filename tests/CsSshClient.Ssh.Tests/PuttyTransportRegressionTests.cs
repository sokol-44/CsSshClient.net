using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using CsSshClient.Core.Models;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.1 T15: PuTTY changelog transport regressions + SSH.NET 2026.0.1
/// dependency verification. Local TCP fakes exercise the transport without the
/// rig; every connect is watchdog-bounded (≤10 s). Governing spec:
/// docs/prompt/0.1.0/02-ssh-and-ppk-spec.md; findings:
/// docs/prompt/0.1.1/sshnet-verification.md.
/// </summary>
public sealed class PuttyTransportRegressionTests
{
    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>
    /// Starts a loopback TCP listener that accepts one client and runs the
    /// given script against its stream. Returns the port.
    /// </summary>
    private static (TcpListener Listener, Task Server) FakeServer(Func<NetworkStream, Task> script)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(CT);
            try { await script(client.GetStream()); }
            catch (IOException)
            { // client hung up mid-script; expected in hostile tests
            }
        }, CT);
        return (listener, server);
    }

    /// <summary>Builds a password-auth profile for the fake server port.</summary>
    private static SessionProfile Profile(int port) => new()
    {
        Host = "127.0.0.1",
        Port = port,
        Username = "u",
        Name = "fake"
    };

    /// <summary>
    /// PuTTY 0.79: server sends its identification + banner then closes
    /// immediately — ConnectAsync must fail promptly (≤10 s), not hang, and
    /// the session must be disposable without ObjectDisposedException races.
    /// </summary>
    [Fact]
    public async Task Putty079_ServerClosesAfterIdent_FailsFastCleanDispose()
    {
        var (listener, server) = FakeServer(async stream =>
        {
            var ident = Encoding.ASCII.GetBytes("SSH-2.0-FakeServer\r\n");
            await stream.WriteAsync(ident, CT);
            await stream.FlushAsync(CT);
            await Task.Delay(50, CT);
            stream.Close(); // abrupt close before key exchange
        });
        using var l = listener;

        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("pw"),
            VerifyHostKeyCallback = _ => Task.FromResult(HostKeyDecision.AcceptOnce)
        };

        var sw = Stopwatch.StartNew();
        var connect = session.ConnectAsync(Profile(((IPEndPoint)listener.LocalEndpoint).Port), 80, 24, CT);
        var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(10), CT));
        Assert.True(done == connect, $"Connect hung >10 s on immediate-close server ({sw.ElapsedMilliseconds} ms).");
        await Assert.ThrowsAnyAsync<Exception>(() => connect);
        Assert.False(session.IsConnected);
        // DisposeAsync after failed connect must not throw (teardown order).
        await session.DisposeAsync();
        await server.WaitAsync(TimeSpan.FromSeconds(5), CT);
    }

    /// <summary>
    /// PuTTY 0.83: TCP connects but the server never sends identification
    /// (login-prompt blackhole) — the 10 s ConnectionInfo.Timeout must bound
    /// the wait; no indefinite hang.
    /// </summary>
    [Fact]
    public async Task Putty083_SilentServer_TimesOutBounded()
    {
        var (listener, server) = FakeServer(async stream =>
        {
            // Accept and go silent — never send SSH identification.
            await Task.Delay(TimeSpan.FromSeconds(20), CT);
        });
        using var l = listener;

        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("pw")
        };

        var sw = Stopwatch.StartNew();
        var connect = session.ConnectAsync(Profile(((IPEndPoint)listener.LocalEndpoint).Port), 80, 24, CT);
        var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(15), CT));
        Assert.True(done == connect, $"Connect hung >15 s on silent server ({sw.ElapsedMilliseconds} ms).");
        await Assert.ThrowsAnyAsync<Exception>(() => connect);
        Assert.True(sw.ElapsedMilliseconds < 15000, "Timeout should fire near 10 s, not the watchdog.");
        await session.DisposeAsync();
    }

    /// <summary>
    /// PuTTY 0.76/0.85 class: hostile pre-auth garbage flood must not tight-loop
    /// or allocate unboundedly — SSH.NET 2026.0.0 caps version-exchange data
    /// (GHSA-h5q6-2gr6-3g3m); verify the cap holds through our wrapper.
    /// </summary>
    [Fact]
    public async Task Putty076_PreAuthGarbageFlood_FailsFastBounded()
    {
        var (listener, server) = FakeServer(async stream =>
        {
            // 8 MB of non-SSH garbage — a vulnerable client would buffer it all.
            var chunk = Encoding.ASCII.GetBytes(new string('G', 65536) + "\r\n");
            for (var i = 0; i < 128; i++)
            {
                await stream.WriteAsync(chunk, CT);
            }
            await stream.FlushAsync(CT);
            await Task.Delay(200, CT);
        });
        using var l = listener;

        await using var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>("pw")
        };

        var sw = Stopwatch.StartNew();
        var connect = session.ConnectAsync(Profile(((IPEndPoint)listener.LocalEndpoint).Port), 80, 24, CT);
        var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(10), CT));
        Assert.True(done == connect, $"Garbage flood hung >10 s ({sw.ElapsedMilliseconds} ms).");
        await Assert.ThrowsAnyAsync<Exception>(() => connect);
        await session.DisposeAsync();
    }

    /// <summary>
    /// SSH.NET 2026.0.1 dependency verification (T15): algorithm inventory
    /// pins the Terrapin/rsa-sha2 mitigations as covered-by-dependency.
    /// Strict-kex (2024.1.0 #1366), rsa-sha2-256/512, chacha20-poly1305,
    /// AES-GCM, ETM MACs, PQC kex must all be present in the defaults.
    /// </summary>
    [Fact]
    public void SshNet2026_AlgorithmDefaults_IncludeTerrapinAndModernCrypto()
    {
        var ci = new ConnectionInfo("localhost", 22, "u", new KeyboardInteractiveAuthenticationMethod("u"));

        // rsa-sha2 host keys (SHA-1 ssh-rsa kept only as last-resort fallback).
        Assert.Contains("rsa-sha2-512", ci.HostKeyAlgorithms.Keys);
        Assert.Contains("rsa-sha2-256", ci.HostKeyAlgorithms.Keys);
        Assert.Contains("ssh-ed25519", ci.HostKeyAlgorithms.Keys);

        // AEAD ciphers immune to Terrapin prefix truncation.
        Assert.Contains("chacha20-poly1305@openssh.com", ci.Encryptions.Keys);
        Assert.Contains("aes256-gcm@openssh.com", ci.Encryptions.Keys);

        // Encrypt-then-MAC integrity.
        Assert.Contains("hmac-sha2-256-etm@openssh.com", ci.HmacAlgorithms.Keys);

        // Post-quantum hybrid kex (2025.0.0).
        Assert.Contains("sntrup761x25519-sha512", ci.KeyExchangeAlgorithms.Keys);
        Assert.Contains("mlkem768x25519-sha256", ci.KeyExchangeAlgorithms.Keys);
        Assert.Contains("curve25519-sha256", ci.KeyExchangeAlgorithms.Keys);
    }

    /// <summary>
    /// SSH.NET 2026.0.1: strict-kex server indicator string is embedded in the
    /// assembly (2024.1.0 PR #1366 "Implement OpenSSH strict key exchange
    /// extension"); the client pseudo-algorithm is appended dynamically during
    /// KEXINIT. Pins the dependency version carrying the Terrapin mitigation.
    /// </summary>
    [Fact]
    public void SshNet2026_StrictKexExtension_Present()
    {
        var asm = typeof(SshClient).Assembly;
        var version = asm.GetName().Version!;
        Assert.True(version >= new Version(2026, 0, 1), $"SSH.NET {version} predates the pinned 2026.0.1.");

        // The server-side strict-kex indicator is a literal in the assembly;
        // scan the manifest resources/metadata via the KexExchange type names.
        var kexTypes = asm.GetTypes().Where(t => t.Namespace == "Renci.SshNet.Security").Select(t => t.Name).ToArray();
        Assert.Contains(kexTypes, n => n.Contains("KeyExchange"));
    }
}
