using System.Buffers.Binary;
using LightSshClient.Core.Services;
using LightSshClient.Ssh.Agent;

namespace LightSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: hostile ssh-agent replies through the production
/// <see cref="SshAgentClient"/> parser (ListIdentities + Sign). Input layout:
/// byte 0 selects the operation (&amp;1: listing / sign), remaining bytes are
/// the RAW framed reply stream (uint32 BE length + payload, possibly several
/// frames, possibly truncated/oversized). Served through the
/// <see cref="AgentConnection"/> Stream seam — no pipes, no live agent.
/// Contract: only <see cref="SshAgentException"/> may escape (malformed reply,
/// bad lengths, EOF); IndexOutOfRange/Overflow/etc. are findings.
/// </summary>
internal static class AgentTarget
{
    /// <summary>Parses one hostile agent reply stream.</summary>
    /// <param name="data">Operation selector byte + raw reply bytes.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        // Diagnostics off: stderr floods under the parser lock destroyed
        // throughput in 0.1.1 hostile-stream work; keep the campaign fast.
        DebugLog.Level = DiagnosticLevel.Off;
        if (data.Length == 0)
        {
            return; // nothing to serve; both calls would fail on EOF anyway
        }

        var op = data[0] & 1;
        using var connection = new AgentConnection(new ReplyStream(data[1..].ToArray()));
        using var client = new SshAgentClient(connection);

        try
        {
            if (op == 0)
            {
                var identities = client.ListIdentities();
                // Exercise downstream public-data derivations on every parsed
                // identity (fingerprint hashing, key-type extraction, alg map).
                foreach (var identity in identities)
                {
                    _ = identity.Fingerprint;
                    _ = SshAgentClient.AlgorithmsFor(identity);
                }
            }
            else
            {
                // Sign parses the reply through the same BlobReader; the
                // identity is synthetic public data (valid ed25519 blob shape).
                var identity = new AgentIdentity(Ed25519Blob, "fuzz");
                _ = client.Sign(identity, "ssh-ed25519", [1, 2, 3, 4]);
            }
        }
        catch (SshAgentException)
        {
            // Expected: hostile/truncated/malformed replies are rejected with
            // the protocol exception (spec 0.1.4 §5); not a finding.
        }
    }

    // Minimal well-formed ssh-ed25519 public blob: string("ssh-ed25519") +
    // string(32 zero bytes). Public data only — never a real key.
    private static readonly byte[] Ed25519Blob = BuildBlob();

    /// <summary>
    /// Duplex scripted stream: writes (the client's framed request) are
    /// discarded; reads serve the hostile reply bytes, then EOF. Mirrors the
    /// mock seam used by AgentProtocolTests, without any real transport.
    /// </summary>
    private sealed class ReplyStream(byte[] replies) : Stream
    {
        private int _offset;

        /// <inheritdoc/>
        public override bool CanRead => true;
        /// <inheritdoc/>
        public override bool CanSeek => false;
        /// <inheritdoc/>
        public override bool CanWrite => true;
        /// <inheritdoc/>
        public override long Length => throw new NotSupportedException();
        /// <inheritdoc/>
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        /// <inheritdoc/>
        public override void Flush() { }
        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count)
        {
            // Serve as much as remains (partial reads are legal); 0 = EOF.
            var n = Math.Min(count, replies.Length - _offset);
            if (n <= 0) { return 0; }
            replies.AsSpan(_offset, n).CopyTo(buffer.AsSpan(offset, n));
            _offset += n;
            return n;
        }
        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();
        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) { /* request discarded */ }
    }

    /// <summary>Builds the synthetic ed25519 blob.</summary>
    private static byte[] BuildBlob()
    {
        var type = "ssh-ed25519"u8.ToArray();
        var blob = new byte[4 + type.Length + 4 + 32];
        BinaryPrimitives.WriteUInt32BigEndian(blob, (uint)type.Length);
        type.CopyTo(blob, 4);
        BinaryPrimitives.WriteUInt32BigEndian(blob.AsSpan(4 + type.Length), 32);
        return blob;
    }
}
