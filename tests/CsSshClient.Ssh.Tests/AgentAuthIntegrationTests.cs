using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using CsSshClient.Ssh.Agent;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.4 T2: agent auth integration — method order, IdentityAgent semantics,
/// graceful fallback when the agent is unreachable, source/sign adapter
/// behavior against an in-proc pipe agent. Live sshd auth is RigProbe's job.
/// </summary>
[Collection("SshDebugLog")]
public sealed class AgentAuthIntegrationTests : IDisposable
{
    /// <summary>Restores the process-wide debug hub after each test.</summary>
    public void Dispose() => DebugLog.Reset();

    /// <summary>Builds an SSH length-prefixed string.</summary>
    private static byte[] Str(byte[] value)
    {
        var result = new byte[4 + value.Length];
        BinaryPrimitives.WriteUInt32BigEndian(result, (uint)value.Length);
        value.CopyTo(result, 4);
        return result;
    }

    /// <summary>Builds an SSH string from ASCII text.</summary>
    private static byte[] Str(string value) => Str(Encoding.ASCII.GetBytes(value));

    /// <summary>Concatenates byte chunks.</summary>
    private static byte[] Cat(params byte[][] chunks)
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

    /// <summary>uint32 big-endian bytes.</summary>
    private static byte[] U32(uint value)
    {
        var result = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(result, value);
        return result;
    }

    /// <summary>Minimal ed25519 public-key blob.</summary>
    private static byte[] Ed25519Blob() => Cat(Str("ssh-ed25519"), Str(new byte[32]));

    /// <summary>Minimal ssh-rsa public-key blob.</summary>
    private static byte[] RsaBlob() => Cat(Str("ssh-rsa"), Str(new byte[8]));

    /// <summary>
    /// Starts an in-proc pipe agent serving one identity; signs return a canned
    /// wire-format signature (or FAILURE when <paramref name="refuseSign"/>).
    /// Returns the endpoint path; caller disposes the server via the out handle.
    /// </summary>
    private static string StartPipeAgent(byte[] blob, byte[] signatureAlgorithm, bool refuseSign, out PipeAgentServer server)
    {
        server = new PipeAgentServer(blob, signatureAlgorithm, refuseSign);
        return server.EndpointPath;
    }

    /// <summary>Happy: agent method is FIRST, before keyfile/kbd-interactive/password.</summary>
    [Fact]
    public async Task BuildConnectionInfo_AgentFirst()
    {
        var path = StartPipeAgent(Ed25519Blob(), Str("ssh-ed25519"), refuseSign: false, out var server);
        await using var s = server;
        await using var session = new SshNetSession();
        session.PromptSecretCallback = (_, _) => Task.FromResult<string?>(null);
        var profile = new SessionProfile
        {
            Host = "h",
            Username = "u",
            IdentityAgent = path,
            PrivateKeyPath = null,
        };
        var ci = session.BuildConnectionInfo(profile);
        // agent publickey, keyboard-interactive, password (no keyfile configured)
        Assert.IsType<AgentAuthenticationMethod>(ci.AuthenticationMethods[0]);
        Assert.Equal("publickey", ci.AuthenticationMethods[0].Name);
        Assert.IsType<KeyboardInteractiveAuthenticationMethod>(ci.AuthenticationMethods[1]);
    }

    /// <summary>Happy: IdentityAgent=none disables the agent entirely.</summary>
    [Fact]
    public async Task IdentityAgentNone_DisablesAgent()
    {
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        DebugLog.Level = DiagnosticLevel.Detailed;
        try
        {
            await using var session = new SshNetSession();
            var ci = session.BuildConnectionInfo(new SessionProfile { Host = "h", Username = "u", IdentityAgent = "none" });
            Assert.DoesNotContain(ci.AuthenticationMethods, m => m is AgentAuthenticationMethod);
            Assert.Contains("IdentityAgent=none", string.Join("\n", lines));
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
        }
    }

    /// <summary>Unhappy→fallback: dead endpoint logs actionable line; other methods remain.</summary>
    [Fact]
    public async Task DeadAgent_FallsThrough()
    {
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        DebugLog.Level = DiagnosticLevel.Basic;
        try
        {
            await using var session = new SshNetSession();
            var profile = new SessionProfile
            {
                Host = "h",
                Username = "u",
                IdentityAgent = @"\\.\pipe\lsc-dead-" + Guid.NewGuid().ToString("N"),
            };
            var ci = session.BuildConnectionInfo(profile);
            Assert.DoesNotContain(ci.AuthenticationMethods, m => m is AgentAuthenticationMethod);
            Assert.Contains(ci.AuthenticationMethods, m => m is KeyboardInteractiveAuthenticationMethod);
            Assert.Contains("agent unavailable", string.Join("\n", lines));
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
        }
    }

    /// <summary>Unhappy→fallback: agent with zero usable identities is skipped.</summary>
    [Fact]
    public async Task EmptyAgent_Skipped()
    {
        // Server serves an ssh-dss key only → filtered out → zero usable.
        var dssBlob = Cat(Str("ssh-dss"), Str(new byte[16]));
        var path = StartPipeAgent(dssBlob, Str("ssh-dss"), refuseSign: false, out var server);
        await using var s = server;
        await using var session = new SshNetSession();
        var ci = session.BuildConnectionInfo(new SessionProfile { Host = "h", Username = "u", IdentityAgent = path });
        Assert.DoesNotContain(ci.AuthenticationMethods, m => m is AgentAuthenticationMethod);
    }

    /// <summary>Happy: source exposes RSA identity as rsa-sha2-512 + rsa-sha2-256; Data is the blob.</summary>
    [Fact]
    public async Task Source_RsaOffersTwoAlgorithms()
    {
        var path = StartPipeAgent(RsaBlob(), Str("rsa-sha2-512"), refuseSign: false, out var server);
        await using var s = server;
        using var client = new SshAgentClient(AgentConnection.Open(new AgentEndpoint
        {
            Kind = AgentTransportKind.NamedPipe,
            Path = path,
        }));
        var identities = client.ListIdentities();
        using var source = new AgentPrivateKeySource(client, identities);
        Assert.Equal(["rsa-sha2-512", "rsa-sha2-256"], source.HostKeyAlgorithms.Select(a => a.Name));
        Assert.All(source.HostKeyAlgorithms, a => Assert.Equal(RsaBlob(), a.Data));
        // Client auth never verifies its own signatures locally.
        Assert.False(source.HostKeyAlgorithms.First().VerifySignature([1], [2]));
    }

    /// <summary>Happy: Sign round-trips through the pipe agent and returns the wire signature verbatim.</summary>
    [Fact]
    public async Task Source_Sign_ReturnsAgentSignature()
    {
        var sigAlg = Str("ssh-ed25519");
        var path = StartPipeAgent(Ed25519Blob(), sigAlg, refuseSign: false, out var server);
        await using var s = server;
        using var client = new SshAgentClient(AgentConnection.Open(new AgentEndpoint
        {
            Kind = AgentTransportKind.NamedPipe,
            Path = path,
        }));
        using var source = new AgentPrivateKeySource(client, client.ListIdentities());
        var signature = source.HostKeyAlgorithms.Single().Sign([1, 2, 3]);
        // PipeAgentServer signs with a deterministic canned payload.
        Assert.Equal(Cat(sigAlg, Str(new byte[64])), signature);
    }

    /// <summary>Happy: explicit IdentityAgent path overrides SSH_AUTH_SOCK (OpenSSH parity).</summary>
    [Fact]
    public async Task ExplicitIdentityAgent_OverridesSshAuthSock()
    {
        var path = StartPipeAgent(Ed25519Blob(), Str("ssh-ed25519"), refuseSign: false, out var server);
        await using var s = server;
        var old = Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
        try
        {
            // Env points at a dead pipe; the explicit profile path must win.
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", @"\\.\pipe\lsc-dead-env-" + Guid.NewGuid().ToString("N"));
            await using var session = new SshNetSession();
            var ci = session.BuildConnectionInfo(new SessionProfile { Host = "h", Username = "u", IdentityAgent = path });
            Assert.IsType<AgentAuthenticationMethod>(ci.AuthenticationMethods[0]);
        }
        finally
        {
            // Restore process env: other tests (and the rig) rely on it.
            Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", old);
        }
    }

    /// <summary>Happy: IdentityAgent round-trips through JSON storage; legacy files default to null.</summary>
    [Fact]
    public async Task Persistence_IdentityAgent_RoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lsc-agent-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var storage = new JsonSessionStorage(dir);
            var profile = new SessionProfile { Host = "h", IdentityAgent = @"\\.\pipe\custom" };
            await storage.SaveProfilesAsync([profile], TestContext.Current.CancellationToken);
            var loaded = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
            Assert.Equal(@"\\.\pipe\custom", loaded.IdentityAgent);

            await File.WriteAllTextAsync(Path.Combine(dir, "sessions.json"),
                """[{"Host":"legacy","Port":22,"Username":"u"}]""", TestContext.Current.CancellationToken);
            var legacy = Assert.Single(await storage.LoadProfilesAsync(TestContext.Current.CancellationToken));
            Assert.Null(legacy.IdentityAgent);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (IOException)
            { // Best-effort temp cleanup.
            }
        }
    }

    /// <summary>
    /// In-proc named-pipe agent test double (spec §5 mock server): serves one
    /// identity, answers sign requests with a canned signature or FAILURE.
    /// One connection at a time; loops until disposed.
    /// </summary>
    private sealed class PipeAgentServer : IAsyncDisposable
    {
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        /// <summary>Full pipe path clients connect to.</summary>
        public string EndpointPath { get; }

        /// <summary>Starts the scripted agent on a unique pipe name.</summary>
        public PipeAgentServer(byte[] blob, byte[] signatureAlgorithm, bool refuseSign)
        {
            var name = "lsc-agent-" + Guid.NewGuid().ToString("N");
            EndpointPath = @"\\.\pipe\" + name;
            _loop = Task.Run(() => ServeAsync(name, blob, signatureAlgorithm, refuseSign));
        }

        /// <summary>Accepts connections and answers framed requests until cancelled.</summary>
        private async Task ServeAsync(string name, byte[] blob, byte[] signatureAlgorithm, bool refuseSign)
        {
            while (!_cts.IsCancellationRequested)
            {
                var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1);
                try
                {
                    await server.WaitForConnectionAsync(_cts.Token);
                    while (!_cts.IsCancellationRequested)
                    {
                        var header = new byte[4];
                        await server.ReadExactlyAsync(header, _cts.Token);
                        var payload = new byte[BinaryPrimitives.ReadUInt32BigEndian(header)];
                        await server.ReadExactlyAsync(payload, _cts.Token);

                        byte[] reply;
                        if (payload[0] == 11)
                        {
                            // IDENTITIES_ANSWER: one key.
                            reply = Cat([12], U32(1), Str(blob), Str("test-key"));
                        }
                        else if (payload[0] == 13 && !refuseSign)
                        {
                            // SIGN_RESPONSE: canned wire-format signature.
                            reply = Cat([14], Str(Cat(signatureAlgorithm, Str(new byte[64]))));
                        }
                        else
                        {
                            reply = [5]; // FAILURE
                        }

                        await server.WriteAsync(Cat(U32((uint)reply.Length), reply), _cts.Token);
                        await server.FlushAsync(_cts.Token);
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
                {
                    // Client disconnected or shutdown requested: accept the next one.
                }
                finally
                {
                    await server.DisposeAsync();
                }
            }
        }

        /// <summary>Stops the server loop.</summary>
        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            // Unblock WaitForConnectionAsync by connecting once and closing.
            try
            {
                using var poke = new NamedPipeClientStream(".", EndpointPath[@"\\.\pipe\".Length..], PipeDirection.InOut);
                await poke.ConnectAsync(200);
            }
            catch (Exception ex) when (ex is TimeoutException or IOException)
            {
                // Server already gone; nothing to unblock.
            }
            try { await _loop.WaitAsync(TimeSpan.FromSeconds(3)); }
            catch (TimeoutException)
            { // Loop wedged on a pipe op; cancellation already requested.
            }
            _cts.Dispose();
        }
    }
}