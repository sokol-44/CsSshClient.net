using LightSshClient.Core.Services;
using Renci.SshNet;
using Renci.SshNet.Security;

namespace LightSshClient.Ssh.Agent;

/// <summary>
/// Bridges agent-held keys into SSH.NET's publickey authentication WITHOUT
/// reflection (Adapter pattern): SSH.NET 2026.0.1 has no agent support, but
/// <see cref="PrivateKeyAuthenticationMethod"/> accepts any
/// <see cref="IPrivateKeySource"/> — this source exposes agent identities as
/// <see cref="HostAlgorithm"/>s whose Sign delegates to the agent. The base
/// auth method performs all session messaging; private key material never
/// enters this process.
/// </summary>
public sealed class AgentPrivateKeySource : IPrivateKeySource, IDisposable
{
    private readonly SshAgentClient _client;

    /// <summary>Algorithms offered to the server, one entry per (identity, signature algorithm).</summary>
    public IReadOnlyCollection<HostAlgorithm> HostKeyAlgorithms { get; }

    /// <summary>
    /// Lists the agent's identities and builds the algorithm list. Identities
    /// with unsupported key types were already filtered by the client.
    /// </summary>
    /// <param name="client">Connected agent client (owned; disposed with this source).</param>
    /// <param name="identities">Identities from <see cref="SshAgentClient.ListIdentities"/>.</param>
    public AgentPrivateKeySource(SshAgentClient client, IReadOnlyList<AgentIdentity> identities)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(identities);
        _client = client;

        var algorithms = new List<HostAlgorithm>();
        foreach (var identity in identities)
        {
            // RSA identities offer rsa-sha2-512 then rsa-sha2-256 (agent order
            // preserved across identities — the agent's order is user preference).
            foreach (var algorithm in SshAgentClient.AlgorithmsFor(identity))
            {
                algorithms.Add(new AgentHostAlgorithm(algorithm, identity, client));
            }
        }
        HostKeyAlgorithms = algorithms;
    }

    /// <summary>Closes the agent connection (one connection per SSH session).</summary>
    public void Dispose() => _client.Dispose();

    /// <summary>
    /// One offered (identity, signature-algorithm) pair. <see cref="Data"/> is
    /// the agent's public blob verbatim; <see cref="Sign"/> is an agent
    /// round-trip returning the wire-format signature blob — exactly the
    /// format <c>SSH_MSG_USERAUTH_REQUEST</c> expects, so no re-encoding.
    /// </summary>
    private sealed class AgentHostAlgorithm : HostAlgorithm
    {
        private readonly AgentIdentity _identity;
        private readonly SshAgentClient _client;

        /// <summary>Creates the offer for one signature algorithm.</summary>
        /// <param name="name">Signature algorithm (rsa-sha2-*, ssh-ed25519, ecdsa-*).</param>
        /// <param name="identity">Agent identity holding the private key.</param>
        /// <param name="client">Agent connection for signing.</param>
        public AgentHostAlgorithm(string name, AgentIdentity identity, SshAgentClient client)
            : base(name)
        {
            _identity = identity;
            _client = client;
        }

        /// <summary>SSH wire-format public key blob (agent-provided, public data).</summary>
        public override byte[] Data => _identity.Blob;

        /// <summary>
        /// Signs the session-bound payload via the agent. Agent failures
        /// (key removed, confirmation denied) propagate as
        /// <see cref="SshAgentException"/> → SSH.NET treats the offer as
        /// failed and tries the next key/method.
        /// </summary>
        public override byte[] Sign(byte[] data)
        {
            var signature = _client.Sign(_identity, Name, data);
            DebugLog.Emit(DiagnosticLevel.Detailed,
                $"agent: signed with {Name} ({_identity.Fingerprint}), {signature.Length}-byte signature");
            return signature;
        }

        /// <summary>
        /// Not applicable: the private key lives in the agent; verification of
        /// our own signatures never happens in client auth. False is the
        /// conservative answer (no local public-key math on agent blobs).
        /// </summary>
        public override bool VerifySignature(byte[] data, byte[] signature) => false;
    }
}