using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using CsSshClient.Core.Services;

namespace CsSshClient.Ssh.Agent;

/// <summary>
/// One agent-held identity: the SSH wire public-key blob and the agent's
/// comment. The blob's leading string is the key format identifier
/// (ssh-ed25519, ssh-rsa, …-cert-v01@openssh.com).
/// </summary>
/// <param name="Blob">SSH wire-format public key blob (public data, never secret).</param>
/// <param name="Comment">Agent comment (user text; log bounded).</param>
public sealed record AgentIdentity(byte[] Blob, string Comment)
{
    /// <summary>Key format identifier from the blob's first length-prefixed string.</summary>
    public string KeyType { get; } = ReadLeadingString(Blob);

    /// <summary>SHA256 fingerprint of the blob (OpenSSH <c>SHA256:…</c> form, public data).</summary>
    public string Fingerprint => "SHA256:" + Convert.ToBase64String(SHA256.HashData(Blob)).TrimEnd('=');

    /// <summary>
    /// Reads the first length-prefixed string of an SSH blob (key type in key
    /// blobs, algorithm name in signature blobs); empty when malformed.
    /// </summary>
    internal static string ReadLeadingString(byte[] blob)
    {
        if (blob.Length < 4)
        {
            return string.Empty;
        }
        var len = (int)BinaryPrimitives.ReadUInt32BigEndian(blob);
        if (len <= 0 || len > blob.Length - 4)
        {
            return string.Empty;
        }
        return Encoding.ASCII.GetString(blob, 4, len);
    }
}

/// <summary>
/// OpenSSH agent protocol client (spec §3): identity listing and signing over
/// <see cref="AgentConnection"/>. Deliberately minimal — no add/remove/lock
/// operations (key management stays with ssh-add/the agent owner).
/// Protocol constants per draft-miller-ssh-agent.
/// </summary>
public sealed class SshAgentClient : IDisposable
{
    // Request/response message numbers (draft-miller-ssh-agent §3).
    private const byte RequestIdentities = 11;
    private const byte IdentitiesAnswer = 12;
    private const byte SignRequest = 13;
    private const byte SignResponse = 14;
    private const byte Failure = 5;

    /// <summary>SSH_AGENT_RSA_SHA2_256 sign flag.</summary>
    public const uint RsaSha256Flag = 0x02;

    /// <summary>SSH_AGENT_RSA_SHA2_512 sign flag.</summary>
    public const uint RsaSha512Flag = 0x04;

    /// <summary>Identity cap (hostile/buggy agent safety; OpenSSH uses 2048, we halve it).</summary>
    public const int MaxIdentities = 1024;

    /// <summary>Comment bound for logging (user text may be long).</summary>
    private const int MaxCommentLogLength = 256;

    /// <summary>
    /// Signature algorithm names usable with each agent key type. RSA keys are
    /// offered as rsa-sha2-512 then rsa-sha2-256 (never SHA-1 ssh-rsa requests —
    /// modern OpenSSH disables it). sk-* and ssh-dss are skipped (gap register).
    /// </summary>
    private static readonly Dictionary<string, string[]> SignatureAlgorithms = new(StringComparer.Ordinal)
    {
        ["ssh-ed25519"] = ["ssh-ed25519"],
        ["ecdsa-sha2-nistp256"] = ["ecdsa-sha2-nistp256"],
        ["ecdsa-sha2-nistp384"] = ["ecdsa-sha2-nistp384"],
        ["ecdsa-sha2-nistp521"] = ["ecdsa-sha2-nistp521"],
        ["ssh-rsa"] = ["rsa-sha2-512", "rsa-sha2-256"],
        // Certificate variants: same signature algorithms, blob passes through.
        ["ssh-ed25519-cert-v01@openssh.com"] = ["ssh-ed25519"],
        ["ecdsa-sha2-nistp256-cert-v01@openssh.com"] = ["ecdsa-sha2-nistp256"],
        ["ecdsa-sha2-nistp384-cert-v01@openssh.com"] = ["ecdsa-sha2-nistp384"],
        ["ecdsa-sha2-nistp521-cert-v01@openssh.com"] = ["ecdsa-sha2-nistp521"],
        ["rsa-sha2-256-cert-v01@openssh.com"] = ["rsa-sha2-512", "rsa-sha2-256"],
        ["rsa-sha2-512-cert-v01@openssh.com"] = ["rsa-sha2-512", "rsa-sha2-256"],
    };

    private readonly AgentConnection _connection;

    /// <summary>Wraps an open agent connection (owned; disposed with the client).</summary>
    /// <param name="connection">Connected framed channel.</param>
    public SshAgentClient(AgentConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
    }

    /// <summary>
    /// Lists agent identities (SSH_AGENTC_REQUEST_IDENTITIES). Unsupported key
    /// types are skipped with a level-2 line rather than failing the listing.
    /// </summary>
    /// <returns>Usable identities in agent order (agent order = user preference).</returns>
    public IReadOnlyList<AgentIdentity> ListIdentities()
    {
        var reply = _connection.Request([RequestIdentities]);
        var reader = new BlobReader(reply);
        if (reader.ReadByte() != IdentitiesAnswer)
        {
            throw new SshAgentException("agent did not answer the identity request (expected SSH_AGENT_IDENTITIES_ANSWER)");
        }

        var count = reader.ReadUInt32();
        if (count > MaxIdentities)
        {
            throw new SshAgentException($"agent reported {count} identities (> {MaxIdentities}; malformed or hostile agent)");
        }

        var identities = new List<AgentIdentity>((int)count);
        for (var i = 0; i < count; i++)
        {
            var blob = reader.ReadString();
            var comment = reader.ReadStringUtf8();
            var identity = new AgentIdentity(blob, comment);
            if (!SignatureAlgorithms.ContainsKey(identity.KeyType))
            {
                // sk-* (FIDO), ssh-dss, unknown future types: not usable here.
                DebugLog.Emit(DiagnosticLevel.Detailed,
                    $"agent: skipping unsupported key type '{identity.KeyType}' ({identity.Fingerprint})");
                continue;
            }
            identities.Add(identity);
        }
        return identities;
    }

    /// <summary>
    /// Signature algorithm names to offer for an identity, in preference order.
    /// Empty when the key type is unsupported.
    /// </summary>
    /// <param name="identity">Agent identity.</param>
    public static IReadOnlyList<string> AlgorithmsFor(AgentIdentity identity)
        => SignatureAlgorithms.TryGetValue(identity.KeyType, out var algs) ? algs : [];

    /// <summary>
    /// Signs <paramref name="data"/> with the identity's key
    /// (SSH_AGENTC_SIGN_REQUEST). Returns the agent's signature blob verbatim
    /// — it is already in SSH wire format <c>string(algorithm)+string(sig)</c>,
    /// which is exactly what SSH_MSG_USERAUTH_REQUEST expects.
    /// </summary>
    /// <param name="identity">Key to sign with (must come from ListIdentities).</param>
    /// <param name="algorithm">Requested signature algorithm (rsa-sha2-* for RSA).</param>
    /// <param name="data">Session-bound signature payload from the auth method.</param>
    /// <returns>Wire-format signature blob.</returns>
    public byte[] Sign(AgentIdentity identity, string algorithm, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(data);

        // RSA SHA-2 flags (spec §3): without them old agents sign SHA-1.
        var flags = algorithm switch
        {
            "rsa-sha2-256" => RsaSha256Flag,
            "rsa-sha2-512" => RsaSha512Flag,
            _ => 0u,
        };

        var request = new BlobWriter();
        request.WriteByte(SignRequest);
        request.WriteString(identity.Blob);
        request.WriteString(data);
        request.WriteUInt32(flags);

        // Level 2: algorithm + size only - data contains the session id (not a
        // secret, but noise); the signature itself is never logged.
        DebugLog.Emit(DiagnosticLevel.Detailed,
            $"agent: sign request {algorithm} ({identity.Fingerprint}), {data.Length} bytes, flags 0x{flags:x2}");

        var requestBytes = request.ToArray();
        byte[]? reply = null;
        try
        {
            reply = _connection.Request(requestBytes);
            var reader = new BlobReader(reply);
            var type = reader.ReadByte();
            if (type == Failure)
            {
                // Agent refused (key removed, confirmation denied, locked agent).
                throw new SshAgentException($"agent refused to sign with {identity.Fingerprint} (key removed, locked, or confirmation denied)");
            }
            if (type != SignResponse)
            {
                throw new SshAgentException($"unexpected agent reply type {type} to sign request");
            }

            var signature = reader.ReadString();

            // Old agents ignore the SHA-2 flags and return an ssh-rsa (SHA-1)
            // signature. Pass it through - the server will reject it and we try
            // the next algorithm/key; never silently rewrite the request.
            var returnedAlg = AgentIdentity.ReadLeadingString(signature);
            if (returnedAlg != algorithm)
            {
                DebugLog.Emit(DiagnosticLevel.Basic,
                    $"agent returned '{returnedAlg}' signature for '{algorithm}' request (old agent?); server may reject it");
            }
            return signature;
        }
        finally
        {
            ZeroOwnedBuffer(requestBytes);
            ZeroOwnedBuffer(reply);
        }
    }

    /// <summary>Logs an identity listing summary (level 1 count, level 2 per-key public fingerprints).</summary>
    /// <param name="endpointPath">Endpoint for context (path only).</param>
    /// <param name="identities">Listed identities.</param>
    public static void LogIdentities(string endpointPath, IReadOnlyList<AgentIdentity> identities)
    {
        DebugLog.Emit(DiagnosticLevel.Basic, $"agent {endpointPath}: {identities.Count} usable identities");
        foreach (var identity in identities)
        {
            var comment = identity.Comment.Length > MaxCommentLogLength
                ? identity.Comment[..MaxCommentLogLength] + "…"
                : identity.Comment;
            DebugLog.Emit(DiagnosticLevel.Detailed,
                $"agent identity {identity.KeyType} {identity.Fingerprint} '{comment}'");
        }
    }

    /// <summary>Best-effort zeroing of owned sensitive byte buffers (0.2.17 T3). No-op for null/empty.</summary>
    internal static void ZeroOwnedBuffer(byte[]? buffer)
    {
        if (buffer is { Length: > 0 })
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    /// <summary>Closes the agent connection.</summary>
    public void Dispose() => _connection.Dispose();

    /// <summary>Big-endian SSH string/uint writer for agent requests.</summary>
    private sealed class BlobWriter
    {
        private readonly ArrayBufferWriter<byte> _buffer = new();

        /// <summary>Appends one byte.</summary>
        public void WriteByte(byte value)
        {
            var span = _buffer.GetSpan(1);
            span[0] = value;
            _buffer.Advance(1);
        }

        /// <summary>Appends a uint32 big-endian.</summary>
        public void WriteUInt32(uint value)
        {
            Span<byte> tmp = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(tmp, value);
            _buffer.Write(tmp);
        }

        /// <summary>Appends a length-prefixed byte string.</summary>
        public void WriteString(byte[] value)
        {
            WriteUInt32((uint)value.Length);
            _buffer.Write(value);
        }

        /// <summary>Returns the accumulated payload.</summary>
        public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Bounds-checked big-endian reader for agent replies. Every read validates
    /// against the remaining buffer — a hostile/truncated agent message throws
    /// <see cref="SshAgentException"/>, never IndexOutOfRange (spec §5 fuzz cases).
    /// </summary>
    private sealed class BlobReader
    {
        private readonly byte[] _data;
        private int _offset;

        /// <summary>Wraps a reply payload.</summary>
        public BlobReader(byte[] data) => _data = data;

        /// <summary>Reads one byte.</summary>
        public byte ReadByte()
        {
            Ensure(1);
            return _data[_offset++];
        }

        /// <summary>Reads a uint32 big-endian.</summary>
        public uint ReadUInt32()
        {
            Ensure(4);
            var value = BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(_offset, 4));
            _offset += 4;
            return value;
        }

        /// <summary>Reads a length-prefixed byte string.</summary>
        public byte[] ReadString()
        {
            var len = ReadUInt32();
            if (len > (uint)(_data.Length - _offset))
            {
                throw new SshAgentException($"agent string length {len} exceeds remaining {_data.Length - _offset} bytes (truncated reply)");
            }
            var value = _data.AsSpan(_offset, (int)len).ToArray();
            _offset += (int)len;
            return value;
        }

        /// <summary>Reads a length-prefixed UTF-8 string (comments).</summary>
        public string ReadStringUtf8() => Encoding.UTF8.GetString(ReadString());

        /// <summary>Throws when fewer than <paramref name="count"/> bytes remain.</summary>
        private void Ensure(int count)
        {
            if (_data.Length - _offset < count)
            {
                throw new SshAgentException($"agent reply truncated: need {count} bytes at offset {_offset}, have {_data.Length - _offset}");
            }
        }
    }
}