using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using CsSshClient.Core.Services;
using CsSshClient.Ssh.Agent;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.4 T1: agent endpoint resolution, framing, and protocol client
/// (docs/project-prompts/0.1.4-add-agents.md §1–3, §5 mock tests). Real named-pipe servers for
/// busy/not-found cases; scripted in-memory stream for malformed/partial reads.
/// </summary>
[Collection("SshDebugLog")]
public sealed class AgentProtocolTests : IDisposable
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

    /// <summary>Minimal ed25519 public-key blob (type string + 32-byte key).</summary>
    private static byte[] Ed25519Blob() => Cat(Str("ssh-ed25519"), Str(new byte[32]));

    // ---- Endpoint resolution (spec §1) ----

    /// <summary>Happy: SSH_AUTH_SOCK named pipe wins over the Windows default.</summary>
    [Theory]
    [InlineData(@"\\.\pipe\custom-agent")]
    [InlineData("//./pipe/custom-agent")]
    public void Resolve_SshAuthSockPipe_Wins(string value)
    {
        Assert.True(AgentEndpoint.TryResolve(value, isWindows: true, out var ep, out var error), error);
        Assert.Equal(AgentTransportKind.NamedPipe, ep!.Kind);
        Assert.Equal(@"\\.\pipe\custom-agent", ep.Path);
    }

    /// <summary>Happy: unset SSH_AUTH_SOCK on Windows → default OpenSSH pipe.</summary>
    [Fact]
    public void Resolve_UnsetWindows_DefaultPipe()
    {
        Assert.True(AgentEndpoint.TryResolve(null, isWindows: true, out var ep, out _));
        Assert.Equal(AgentEndpoint.WindowsDefaultPipe, ep!.Path);
        Assert.True(AgentEndpoint.TryResolve("  ", isWindows: true, out var ep2, out _));
        Assert.Equal(AgentEndpoint.WindowsDefaultPipe, ep2!.Path);
    }

    /// <summary>Happy: Unix SSH_AUTH_SOCK → AF_UNIX socket path.</summary>
    [Fact]
    public void Resolve_UnixSocket()
    {
        Assert.True(AgentEndpoint.TryResolve("/tmp/agent.sock", isWindows: false, out var ep, out _));
        Assert.Equal(AgentTransportKind.UnixSocket, ep!.Kind);
        Assert.Equal("/tmp/agent.sock", ep.Path);
    }

    /// <summary>Unhappy: Cygwin/MSYS socket-file path on Windows → actionable error.</summary>
    [Fact]
    public void Resolve_CygwinPathOnWindows_Rejected()
    {
        Assert.False(AgentEndpoint.TryResolve("/tmp/ssh-abc/agent.123", isWindows: true, out _, out var error));
        Assert.Contains("Cygwin/MSYS", error);
    }

    /// <summary>Unhappy: unset on Unix → error (no default endpoint).</summary>
    [Fact]
    public void Resolve_UnsetUnix_Error()
    {
        Assert.False(AgentEndpoint.TryResolve(null, isWindows: false, out _, out var error));
        Assert.Contains("SSH_AUTH_SOCK", error);
    }

    // ---- Framing (spec §2, §5) ----

    /// <summary>Happy: request is framed uint32 BE + payload; reply parsed.</summary>
    [Fact]
    public void Request_Framing_RoundTrip()
    {
        var replyPayload = new byte[] { 12, 0, 0, 0, 0 }; // identities answer, 0 keys
        var stream = new ScriptedStream(Cat(U32((uint)replyPayload.Length), replyPayload));
        using var conn = new AgentConnection(stream);
        var reply = conn.Request([11]);
        Assert.Equal(replyPayload, reply);
        Assert.Equal(Cat(U32(1), [11]), stream.Written.ToArray());
    }

    /// <summary>0.2.17 T3: owned sensitive buffers are zeroed (best-effort boundary).</summary>
    [Fact]
    public void ZeroOwnedBuffer_ClearsBytes()
    {
        var buf = new byte[] { 1, 2, 3, 4, 5 };
        SshAgentClient.ZeroOwnedBuffer(buf);
        Assert.All(buf, b => Assert.Equal(0, b));

        SshAgentClient.ZeroOwnedBuffer(Array.Empty<byte>());
        SshAgentClient.ZeroOwnedBuffer(null);
    }

    /// <summary>Happy: reply arriving in 1-byte chunks (partial reads) still parses.</summary>
    [Fact]
    public void Request_PartialReads_Handled()
    {
        var payload = new byte[] { 12, 1, 2, 3 };
        var stream = new ScriptedStream(Cat(U32(4), payload), maxReadChunk: 1);
        using var conn = new AgentConnection(stream);
        Assert.Equal(payload, conn.Request([11]));
    }

    /// <summary>Unhappy: zero / oversized reply length rejected before allocation.</summary>
    [Theory]
    [InlineData(0u)]
    [InlineData(256u * 1024 + 1)]
    [InlineData(uint.MaxValue)]
    public void Request_MalformedLength_Rejected(uint length)
    {
        var stream = new ScriptedStream(U32(length));
        using var conn = new AgentConnection(stream);
        var ex = Assert.Throws<SshAgentException>(() => conn.Request([11]));
        Assert.Contains("length", ex.Message);
    }

    /// <summary>Unhappy: EOF mid-reply → truncated-reply error, not a hang.</summary>
    [Fact]
    public void Request_TruncatedReply_Rejected()
    {
        var stream = new ScriptedStream(Cat(U32(10), [1, 2, 3])); // promises 10, delivers 3
        using var conn = new AgentConnection(stream);
        Assert.Contains("truncated", Assert.Throws<SshAgentException>(() => conn.Request([11])).Message);
    }

    /// <summary>Unhappy: empty/oversized outgoing request rejected locally.</summary>
    [Fact]
    public void Request_InvalidOutgoingLength_Rejected()
    {
        using var conn = new AgentConnection(new ScriptedStream([]));
        Assert.Throws<SshAgentException>(() => conn.Request([]));
        Assert.Throws<SshAgentException>(() => conn.Request(new byte[AgentConnection.MaxMessageLength + 1]));
    }

    // ---- Real named pipe (spec §5: busy, not found) ----

    /// <summary>Unhappy: pipe absent (service stopped) → actionable SshAgentException.</summary>
    [Fact]
    public void Open_PipeNotFound_ActionableError()
    {
        var ep = new AgentEndpoint
        {
            Kind = AgentTransportKind.NamedPipe,
            Path = @"\\.\pipe\lsc-absent-" + Guid.NewGuid().ToString("N"),
        };
        var ex = Assert.Throws<SshAgentException>(() => AgentConnection.Open(ep, TimeSpan.FromMilliseconds(300)));
        Assert.Contains("Get-Service ssh-agent", ex.Message);
        Assert.Contains(ep.Path, ex.Message);
    }

    /// <summary>
    /// Unhappy: all pipe instances busy → connect retries until the budget
    /// expires (ERROR_PIPE_BUSY path), then actionable error. Single-instance
    /// server held by a first client.
    /// Windows named pipes signal a busy single instance via ERROR_PIPE_BUSY
    /// (retried by NamedPipeClientStream until the connect budget expires); Unix
    /// named pipes are AF_UNIX sockets, where the second client is absorbed by
    /// the listen backlog instead of failing — the busy scenario is therefore
    /// Windows-specific and skipped on Unix (per-OS expectation divergence).
    /// </summary>
    [Fact]
    public void Open_PipeBusy_TimesOutCleanly()
    {
        Assert.SkipWhen(!OperatingSystem.IsWindows(), "Windows named pipes signal a busy single instance via ERROR_PIPE_BUSY; Unix AF_UNIX backlog absorbs the client.");

        var name = "lsc-busy-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1);
        using var holder = new NamedPipeClientStream(".", name, PipeDirection.InOut);
        holder.Connect(2000);
        server.WaitForConnection();

        var ep = new AgentEndpoint { Kind = AgentTransportKind.NamedPipe, Path = @"\\.\pipe\" + name };
        Assert.Throws<SshAgentException>(() => AgentConnection.Open(ep, TimeSpan.FromMilliseconds(300)));
    }

    /// <summary>Unhappy (Unix): missing SSH_AUTH_SOCK socket fails fast with a clean error (no busy-pipe polling).</summary>
    [Fact]
    public void Open_UnixMissingSocket_FailsFast()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "AF_UNIX missing-socket behavior is Unix-specific.");
        var path = Path.Combine(Path.GetTempPath(), "lsc-missing-" + Guid.NewGuid().ToString("N")[..8] + ".sock");
        var ep = new AgentEndpoint { Kind = AgentTransportKind.UnixSocket, Path = path };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ex = Assert.Throws<SshAgentException>(() => AgentConnection.Open(ep, TimeSpan.FromSeconds(2)));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"missing unix socket should fail fast (took {sw.Elapsed})");
        Assert.Contains(path, ex.Message);
    }

    /// <summary>Unhappy (Unix): stale socket path (file exists, no listener) fails cleanly.</summary>
    [Fact]
    public void Open_UnixStaleSocket_FailsCleanly()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "AF_UNIX stale-socket behavior is Unix-specific.");
        var path = Path.Combine(Path.GetTempPath(), "lsc-stale-" + Guid.NewGuid().ToString("N")[..8] + ".sock");
        File.WriteAllText(path, string.Empty);
        try
        {
            var ep = new AgentEndpoint { Kind = AgentTransportKind.UnixSocket, Path = path };
            var ex = Assert.Throws<SshAgentException>(() => AgentConnection.Open(ep, TimeSpan.FromMilliseconds(500)));
            Assert.Contains(path, ex.Message);
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    /// <summary>Unhappy (Unix): a wedged unix agent (accepts but never replies) hits the I/O budget.</summary>
    [Fact]
    public async Task Request_UnixWedgedAgent_TimesOut()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "AF_UNIX timeout path is Unix-specific.");
        var path = Path.Combine(Path.GetTempPath(), "lsc-wedged-" + Guid.NewGuid().ToString("N")[..8] + ".sock");
        if (File.Exists(path)) File.Delete(path);
        using var listen = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
        listen.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(path));
        listen.Listen(1);
        try
        {
            var ep = new AgentEndpoint { Kind = AgentTransportKind.UnixSocket, Path = path };
            using var conn = AgentConnection.Open(ep, TimeSpan.FromSeconds(2));
            using var server = await listen.AcceptAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TestContext.Current.CancellationToken);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ex = Assert.Throws<SshAgentException>(() => conn.Request([11]));
            Assert.Contains("timed out", ex.Message);
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), "I/O budget not enforced");
        }
        finally
        {
            try { listen.Close(); } catch { }
            try { File.Delete(path); } catch { }
        }
    }

    /// <summary>Unhappy (Unix): restrictive socket perms produce a clean agent-unavailable error (no hang/crash).</summary>
    [Fact]
    public void Open_UnixRestrictivePerms_FailsCleanly()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "AF_UNIX permission behavior is Unix-specific.");
        Assert.SkipWhen(Environment.UserName == "root", "root may bypass permission checks.");
        if (OperatingSystem.IsWindows()) return; // analyzer guard

        var path = Path.Combine(Path.GetTempPath(), "lsc-perm-" + Guid.NewGuid().ToString("N")[..8] + ".sock");
        if (File.Exists(path)) File.Delete(path);
        using var listen = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
        listen.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(path));
        listen.Listen(1);
        try
        {
            File.SetUnixFileMode(path, UnixFileMode.None);
            var ep = new AgentEndpoint { Kind = AgentTransportKind.UnixSocket, Path = path };
            var ex = Assert.ThrowsAny<Exception>(() => AgentConnection.Open(ep, TimeSpan.FromMilliseconds(500)));
            Assert.True(ex is SshAgentException or UnauthorizedAccessException, $"unexpected exception: {ex}");
        }
        finally
        {
            try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            try { listen.Close(); } catch { }
            try { File.Delete(path); } catch { }
        }
    }

    /// <summary>Unhappy: a wedged agent (no reply) hits the I/O budget → clean error, no hang.</summary>
    [Fact]
    public async Task Request_WedgedAgent_TimesOut()
    {
        var name = "lsc-wedged-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1);
        var ct = TestContext.Current.CancellationToken;
        var acceptTask = server.WaitForConnectionAsync(ct);
        var ep = new AgentEndpoint { Kind = AgentTransportKind.NamedPipe, Path = @"\\.\pipe\" + name };
        using var conn = AgentConnection.Open(ep, TimeSpan.FromSeconds(2));
        await acceptTask.WaitAsync(ct);
        // Server accepts but never replies; Request must fail within the 5 s budget.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ex = Assert.Throws<SshAgentException>(() => conn.Request([11]));
        Assert.Contains("timed out", ex.Message);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), "I/O budget not enforced");
    }

    /// <summary>Happy: real pipe round-trip against a scripted server.</summary>
    [Fact]
    public async Task Open_RealPipe_RequestReply()
    {
        var name = "lsc-rt-" + Guid.NewGuid().ToString("N");
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1);
        var ct = TestContext.Current.CancellationToken;
        var serverTask = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(ct);
            // Read framed request (4-byte length + payload).
            var header = new byte[4];
            await server.ReadExactlyAsync(header, ct);
            var payload = new byte[BinaryPrimitives.ReadUInt32BigEndian(header)];
            await server.ReadExactlyAsync(payload, ct);
            Assert.Equal(11, payload[0]);
            // Reply: identities answer with zero keys.
            var reply = new byte[] { 12, 0, 0, 0, 0 };
            var framed = Cat(U32((uint)reply.Length), reply);
            await server.WriteAsync(framed, ct);
            await server.FlushAsync(ct);
        }, ct);

        var ep = new AgentEndpoint { Kind = AgentTransportKind.NamedPipe, Path = @"\\.\pipe\" + name };
        using var conn = AgentConnection.Open(ep, TimeSpan.FromSeconds(2));
        var response = conn.Request([11]);
        Assert.Equal(new byte[] { 12, 0, 0, 0, 0 }, response);
        await serverTask.WaitAsync(TestContext.Current.CancellationToken);
    }

    // ---- Protocol client (spec §3) ----

    /// <summary>Happy: identity listing parses blob+comment pairs; unsupported types skipped.</summary>
    [Fact]
    public void ListIdentities_ParsesAndFilters()
    {
        var dssBlob = Cat(Str("ssh-dss"), Str(new byte[16]));
        var answer = Cat([12], U32(2),
            Str(Ed25519Blob()), Str("my-key"),
            Str(dssBlob), Str("old-dss"));
        using var client = new SshAgentClient(new AgentConnection(new ScriptedStream(Cat(U32((uint)answer.Length), answer))));
        var identities = client.ListIdentities();
        var identity = Assert.Single(identities);
        Assert.Equal("ssh-ed25519", identity.KeyType);
        Assert.Equal("my-key", identity.Comment);
        Assert.StartsWith("SHA256:", identity.Fingerprint);
    }

    /// <summary>Unhappy: wrong reply type / absurd count / truncated string.</summary>
    [Fact]
    public void ListIdentities_MalformedAnswers_Rejected()
    {
        // Wrong message type (FAILURE).
        using (var c = new SshAgentClient(Framed([5])))
        {
            Assert.Throws<SshAgentException>(() => c.ListIdentities());
        }
        // Count above the cap.
        using (var c = new SshAgentClient(Framed(Cat([12], U32(SshAgentClient.MaxIdentities + 1u)))))
        {
            Assert.Contains("identities", Assert.Throws<SshAgentException>(() => c.ListIdentities()).Message);
        }
        // String length beyond the buffer.
        using (var c = new SshAgentClient(Framed(Cat([12], U32(1), U32(9999)))))
        {
            Assert.Contains("truncated", Assert.Throws<SshAgentException>(() => c.ListIdentities()).Message);
        }
    }

    /// <summary>Happy: RSA identities offer rsa-sha2-512 then -256; sign flags encoded per algorithm.</summary>
    [Theory]
    [InlineData("rsa-sha2-512", 0x04u)]
    [InlineData("rsa-sha2-256", 0x02u)]
    [InlineData("ssh-ed25519", 0x00u)]
    public void Sign_EncodesFlags(string algorithm, uint expectedFlags)
    {
        var blob = algorithm.StartsWith("rsa", StringComparison.Ordinal)
            ? Cat(Str("ssh-rsa"), Str(new byte[8]))
            : Ed25519Blob();
        var identity = new AgentIdentity(blob, "k");
        Assert.Contains(algorithm, SshAgentClient.AlgorithmsFor(identity));

        var sigBlob = Cat(Str(algorithm), Str(new byte[64]));
        var reply = Cat([14], Str(sigBlob));
        var stream = new ScriptedStream(Cat(U32((uint)reply.Length), reply));
        using var client = new SshAgentClient(new AgentConnection(stream));
        var signature = client.Sign(identity, algorithm, [1, 2, 3]);

        // Signature passes through verbatim (already SSH wire format).
        Assert.Equal(sigBlob, signature);

        // Inspect the framed request: type 13, blob, data, flags.
        var written = stream.Written.ToArray();
        var payload = written[4..];
        Assert.Equal(13, payload[0]);
        var flags = BinaryPrimitives.ReadUInt32BigEndian(payload.AsSpan(payload.Length - 4));
        Assert.Equal(expectedFlags, flags);
    }

    /// <summary>Unhappy: agent FAILURE on sign → clean exception naming the fingerprint.</summary>
    [Fact]
    public void Sign_Failure_CleanException()
    {
        var identity = new AgentIdentity(Ed25519Blob(), "k");
        using var client = new SshAgentClient(Framed([5]));
        var ex = Assert.Throws<SshAgentException>(() => client.Sign(identity, "ssh-ed25519", [1]));
        Assert.Contains(identity.Fingerprint, ex.Message);
    }

    /// <summary>Happy path with warning: old agent returns ssh-rsa for rsa-sha2-512 → logged, passed through.</summary>
    [Fact]
    public void Sign_AlgorithmMismatch_LogsAndPassesThrough()
    {
        var lines = new List<string>();
        void Sink(int _, string m) { lock (lines) lines.Add(m); }
        DebugLog.AddSink(Sink);
        DebugLog.Level = DiagnosticLevel.Basic;
        try
        {
            var identity = new AgentIdentity(Cat(Str("ssh-rsa"), Str(new byte[8])), "k");
            var sha1Sig = Cat(Str("ssh-rsa"), Str(new byte[32]));
            using var client = new SshAgentClient(Framed(Cat([14], Str(sha1Sig))));
            var signature = client.Sign(identity, "rsa-sha2-512", [1]);
            Assert.Equal(sha1Sig, signature);
            Assert.Contains("old agent", string.Join("\n", lines));
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
        }
    }

    /// <summary>Wraps a payload as a framed agent reply stream.</summary>
    private static AgentConnection Framed(byte[] payload)
        => new(new ScriptedStream(Cat(U32((uint)payload.Length), payload)));

    /// <summary>
    /// Scripted duplex stream: reads serve canned bytes (optionally in small
    /// chunks to force partial-read handling); writes are captured for
    /// request assertions. Test double for the agent transport seam.
    /// </summary>
    private sealed class ScriptedStream : Stream
    {
        private readonly byte[] _readData;
        private readonly int _maxReadChunk;
        private int _readOffset;

        /// <summary>Captured request bytes.</summary>
        public MemoryStream Written { get; } = new();

        /// <summary>Scripts the reply bytes and optional read chunking.</summary>
        public ScriptedStream(byte[] readData, int maxReadChunk = int.MaxValue)
        {
            _readData = readData;
            _maxReadChunk = maxReadChunk;
        }

        /// <summary>Gets can read.</summary>
        public override bool CanRead => true;
        /// <summary>Gets can seek.</summary>
        public override bool CanSeek => false;
        /// <summary>Gets can write.</summary>
        public override bool CanWrite => true;
        /// <summary>Gets length.</summary>
        public override long Length => throw new NotSupportedException();
        /// <summary>Gets or sets position.</summary>
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        /// <summary>Flush.</summary>
        public override void Flush() { }
        /// <summary>Seek.</summary>
        /// <param name="offset">The offset.</param>
        /// <param name="origin">The origin.</param>
        /// <returns>The result.</returns>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        /// <summary>Sets length.</summary>
        /// <param name="value">The value.</param>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <summary>Serves at most one chunk per call (partial-read simulation).</summary>
        public override int Read(byte[] buffer, int offset, int count)
        {
            var available = Math.Min(count, Math.Min(_maxReadChunk, _readData.Length - _readOffset));
            if (available <= 0)
            {
                return 0; // EOF
            }
            Array.Copy(_readData, _readOffset, buffer, offset, available);
            _readOffset += available;
            return available;
        }

        /// <summary>Captures outgoing bytes.</summary>
        public override void Write(byte[] buffer, int offset, int count) => Written.Write(buffer, offset, count);

        /// <summary>Releases the capture buffer.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Written.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
