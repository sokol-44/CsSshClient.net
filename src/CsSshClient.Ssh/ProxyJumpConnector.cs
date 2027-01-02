using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;

namespace CsSshClient.Ssh;

/// <summary>
/// Test seam for a single jump-host local forward (0.1.34 T4). Production binds
/// an ephemeral loopback port on the jump client and forwards to the next hop.
/// </summary>
internal interface IJumpForward
{
    /// <summary>OS-assigned loopback port after <see cref="Start"/>.</summary>
    uint BoundPort { get; }

    /// <summary>Requests the local listener on the jump host.</summary>
    void Start();

    /// <summary>Stops the listener (safe when never started).</summary>
    void Stop();
}

/// <summary>Production <see cref="IJumpForward"/> backed by SSH.NET local forwarding.</summary>
#pragma warning disable CA1001 // ForwardedPortLocal is owned/disposed by its SshClient; ProxyJumpConnector stops it first
internal sealed class SshJumpForward : IJumpForward
{
    private readonly ForwardedPortLocal _port;

    /// <summary>Creates and attaches an ephemeral loopback forward on a connected jump client.</summary>
    /// <param name="client">Connected jump-host client.</param>
    /// <param name="host">Next hop (or final target) host.</param>
    /// <param name="port">Next hop (or final target) SSH port.</param>
    internal SshJumpForward(SshClient client, string host, uint port)
    {
        // Explicit loopback: Dns.GetHostAddresses("") is ambiguous; 127.0.0.1 is deterministic.
        _port = new ForwardedPortLocal("127.0.0.1", 0, host, port); // DevSkim: ignore DS162092 - intentional loopback bind for ProxyJump
        client.AddForwardedPort(_port);
    }

    /// <inheritdoc/>
    public uint BoundPort => _port.BoundPort;

    /// <inheritdoc/>
    public void Start() => _port.Start();

    /// <inheritdoc/>
    public void Stop() => _port.Stop();
}
#pragma warning restore CA1001

/// <summary>
/// Composes a ProxyJump chain from SSH.NET primitives (0.1.34 T4): each hop is
/// a full SSH connection with its own TOFU/auth, and a local forward on that hop
/// carries the next hop (or the final target). SSH.NET has no native ProxyJump,
/// so this is a design composition — see `Temporary-todo/CsSshClient.net-todo/todo-sshnet-only.md`.
/// </summary>
internal sealed class ProxyJumpConnector : IDisposable
{
    private readonly Func<SessionProfile, CancellationToken, Task<SshClient>> _connect;
    private readonly Func<SshClient, string, uint, IJumpForward> _forwardFactory;
    private readonly Action<DiagnosticLevel, string> _log;
    private readonly List<SshClient> _clients = [];
    private readonly List<IJumpForward> _forwards = [];
    private bool _disposed;

    /// <summary>Creates a connector with injected connection and forward factories (test seam).</summary>
    /// <param name="connect">Connects a client for one hop/target profile.</param>
    /// <param name="forwardFactory">Creates a loopback forward on a connected client.</param>
    /// <param name="log">Diagnostic sink (level 1/2).</param>
    internal ProxyJumpConnector(Func<SessionProfile, CancellationToken, Task<SshClient>> connect,
        Func<SshClient, string, uint, IJumpForward> forwardFactory, Action<DiagnosticLevel, string> log)
    {
        _connect = connect;
        _forwardFactory = forwardFactory;
        _log = log;
    }

    /// <summary>Parsed hops in traversal order (available after <see cref="ConnectAsync"/>).</summary>
    internal IReadOnlyList<JumpHop> Hops { get; private set; } = [];

    /// <summary>Jump clients created so far (used by tests and teardown).</summary>
    internal IReadOnlyList<SshClient> Clients => _clients;

    /// <summary>Local forwards created so far (used by tests and teardown).</summary>
    internal IReadOnlyList<IJumpForward> Forwards => _forwards;

    /// <summary>
    /// Connects all hops in order and returns the effective destination profile
    /// (rewritten to the last hop's loopback forward). The caller connects the
    /// final client itself, preserving its own proxy password/auth handling.
    /// On failure the partial chain is torn down before rethrowing.
    /// </summary>
    /// <param name="profile">Destination profile carrying the ProxyJump spec.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Effective destination profile for the final connection.</returns>
    internal async Task<SessionProfile> ConnectAsync(SessionProfile profile, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!ProxyJumpParser.TryParse(profile.ProxyJump, out var hops, out var parseError))
        {
            throw new ArgumentException($"invalid ProxyJump: {parseError}", nameof(profile));
        }
        Hops = hops;

        try
        {
            var connectHost = hops[0].Host;
            var connectPort = hops[0].Port;
            for (var i = 0; i < hops.Count; i++)
            {
                var hop = hops[i];
                _log(DiagnosticLevel.Basic, $"ProxyJump hop {i + 1}/{hops.Count}: {hop.Username ?? profile.Username}@{connectHost}:{connectPort}");

                var hopProfile = BuildHopProfile(profile, hop, connectHost, connectPort);
                var client = await _connect(hopProfile, ct).ConfigureAwait(false);
                _clients.Add(client);

                // The forward on hop i carries the NEXT hop, or the real target
                // for the last hop. Connecting the next client to the local end
                // therefore walks the chain in the intended order.
                var nextHost = i == hops.Count - 1 ? profile.Host : hops[i + 1].Host;
                var nextPort = i == hops.Count - 1 ? profile.Port : hops[i + 1].Port;
                _log(DiagnosticLevel.Detailed,
                    $"ProxyJump hop {i + 1} local forward 127.0.0.1:0 -> {nextHost}:{nextPort}"); // DevSkim: ignore DS162092

                var forward = _forwardFactory(client, nextHost, (uint)nextPort);
                forward.Start();
                _forwards.Add(forward);

                connectHost = "127.0.0.1"; // DevSkim: ignore DS162092 - intentional loopback target
                connectPort = (int)forward.BoundPort;
            }

            // Destination-only settings are dropped for hops; the final client
            // still uses the destination's own auth, algorithm and proxy config
            // (proxy is cleared — the chain already supplies the transport).
            var targetProfile = profile with
            {
                Host = connectHost,
                Port = connectPort,
                ProxyJump = null,
                Proxy = "none",
                LocalForwards = [],
                RemoteForwards = [],
                DynamicForwards = [],
            };
            _log(DiagnosticLevel.Basic, $"ProxyJump target via 127.0.0.1:{connectPort}"); // DevSkim: ignore DS162092
            return targetProfile;
        }
        catch
        {
            Dispose(); // never leave half-built hops/sockets behind
            throw;
        }
    }

    /// <summary>
    /// Builds a hop profile with only the settings that legitimately apply to a
    /// jump host. Destination-only config (ProxyJump, proxy, forwards, OSC/UI
    /// flags) is deliberately NOT copied — OpenSSH parity.
    /// </summary>
    private static SessionProfile BuildHopProfile(SessionProfile destination, JumpHop hop, string host, int port)
        => new()
        {
            Host = host,
            Port = port,
            Username = hop.Username ?? destination.Username,
            PrivateKeyPath = destination.PrivateKeyPath,
            IdentityFiles = destination.IdentityFiles,
            IdentitiesOnly = destination.IdentitiesOnly,
            IdentityAgent = destination.IdentityAgent,
            ConnectTimeout = destination.ConnectTimeout,
            KeepAliveInterval = destination.KeepAliveInterval,
        };

    /// <summary>Stops forwards and disconnects jump clients in reverse order.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        for (var i = _forwards.Count - 1; i >= 0; i--)
        {
            try
            {
                _forwards[i].Stop();
            }
            catch (Exception ex) when (ex is Renci.SshNet.Common.SshException or System.Net.Sockets.SocketException or InvalidOperationException or ObjectDisposedException)
            {
                // Teardown must not mask the original connect/disconnect reason.
                _log(DiagnosticLevel.Basic, $"ProxyJump forward stop error: {ex.GetType().Name}: {ex.Message}");
            }
        }
        _forwards.Clear();

        for (var i = _clients.Count - 1; i >= 0; i--)
        {
            var client = _clients[i];
            try
            {
                if (client.IsConnected)
                {
                    client.Disconnect();
                }
            }
            catch (Exception ex) when (ex is ObjectDisposedException or Renci.SshNet.Common.SshException or System.Net.Sockets.SocketException)
            {
                // Transport already gone; best-effort cleanup only.
            }
            client.Dispose();
        }
        _clients.Clear();
    }
}

