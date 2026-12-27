using System.Net;
using System.Net.Sockets;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh;

/// <summary>
/// Test seam for one managed port forward (0.1.34 T2). The production implementation
/// wraps an SSH.NET <see cref="ForwardedPort"/>; tests inject fakes so lifecycle and
/// teardown ordering are verified without a live SSH server.
/// </summary>
internal interface IForwardedPortHandle
{
    /// <summary>Forward kind (local/remote/dynamic) for diagnostics.</summary>
    ForwardKind Kind { get; }

    /// <summary>Effective bind address (loopback or <c>0.0.0.0</c> when <c>-g</c>).</summary>
    string BoundHost { get; }

    /// <summary>Actual listening port (OS-assigned value after Start for port 0).</summary>
    uint BoundPort { get; }

    /// <summary>True after a successful <see cref="Start"/>.</summary>
    bool IsStarted { get; }

    /// <summary>Attaches the port to a connected client (<c>AddForwardedPort</c> in production).</summary>
    void Attach(SshClient client);

    /// <summary>Requests the listening port; throws when the server/OS refuses.</summary>
    void Start();

    /// <summary>Stops the listener; must be safe to call when not started.</summary>
    void Stop();
}

/// <summary>
/// Adapter over <see cref="ForwardedPort"/> (0.1.34). Subscribes to the three
/// library events and emits secret-free diagnostics at level 1/2. Bound-port and
/// started-state accessors are captured as delegates because the base class does
/// not declare them uniformly across local/remote/dynamic ports.
/// </summary>
internal sealed class SshForwardedPortHandle : IForwardedPortHandle
{
    private readonly ForwardedPort _port;
    private readonly Func<uint> _boundPort;
    private readonly Func<bool> _isStarted;

    /// <summary>
    /// Creates a handle and wires forwarding events to the diagnostic sink.
    /// </summary>
    /// <param name="port">The constructed (not yet started) SSH.NET port.</param>
    /// <param name="kind">Forward kind for log lines.</param>
    /// <param name="boundHost">Effective bind address used by the factory.</param>
    /// <param name="boundPort">Accessor for the effective listening port.</param>
    /// <param name="isStarted">Accessor for the port's started state.</param>
    /// <param name="log">Diagnostic sink.</param>
    internal SshForwardedPortHandle(ForwardedPort port, ForwardKind kind, string boundHost, Func<uint> boundPort,
        Func<bool> isStarted, Action<DiagnosticLevel, string> log)
    {
        _port = port;
        _boundPort = boundPort;
        _isStarted = isStarted;
        Kind = kind;
        BoundHost = boundHost;

        // Levels 1/2 only: addresses and ports, never credentials or payload.
        _port.Closing += (_, _) => log(DiagnosticLevel.Basic, $"forward {kind} on {boundPort()} closing");
        _port.Exception += (_, e) => log(DiagnosticLevel.Basic,
            $"forward {kind} on {boundPort()} error: {e.Exception.GetType().Name}: {e.Exception.Message}");
        _port.RequestReceived += (_, e) => log(DiagnosticLevel.Detailed,
            $"forward {kind} on {boundPort()} request from {e.OriginatorHost}:{e.OriginatorPort}");
    }

    /// <inheritdoc/>
    public ForwardKind Kind { get; }

    /// <inheritdoc/>
    public string BoundHost { get; }

    /// <inheritdoc/>
    public uint BoundPort => _boundPort();

    /// <inheritdoc/>
    public bool IsStarted => _isStarted();

    /// <inheritdoc/>
    public void Attach(SshClient client) => client.AddForwardedPort(_port);

    /// <inheritdoc/>
    public void Start() => _port.Start();

    /// <inheritdoc/>
    public void Stop() => _port.Stop();
}

/// <summary>
/// Creates SSH.NET forwarded-port objects from parsed specs (0.1.34 T1/T2).
/// Empty bind defaults to loopback; <c>-g</c> maps it to <c>0.0.0.0</c> (server
/// policy may still refuse). No I/O beyond resolving an explicit hostname.
/// </summary>
internal interface IForwardedPortFactory
{
    /// <summary>Creates a handle for one spec without attaching or starting it.</summary>
    IForwardedPortHandle Create(ForwardSpec spec, bool gatewayPorts, Action<DiagnosticLevel, string> log);
}

/// <summary>Production port factory backed by SSH.NET 2026.0.1.</summary>
internal sealed class ForwardedPortFactory : IForwardedPortFactory
{
    /// <inheritdoc/>
    public IForwardedPortHandle Create(ForwardSpec spec, bool gatewayPorts, Action<DiagnosticLevel, string> log)
    {
        ArgumentNullException.ThrowIfNull(spec);

        // OpenSSH parity: no explicit bind = loopback unless -g opts into all interfaces.
        string bind;
        if (spec.BindHost.Length == 0)
        {
            bind = gatewayPorts ? "0.0.0.0" : "127.0.0.1"; // DevSkim: ignore DS162092 - intentional loopback bind for SSH forwarding
        }
        else
        {
            bind = spec.BindHost;
        }
        var boundPort = (uint)spec.BoundPort;

        switch (spec.Kind)
        {
            case ForwardKind.Local:
                var local = new ForwardedPortLocal(bind, boundPort, spec.DestinationHost, (uint)spec.DestinationPort);
                return new SshForwardedPortHandle(local, spec.Kind, bind, () => local.BoundPort, () => local.IsStarted, log);
            case ForwardKind.Remote:
                // Remote binds are resolved to IPAddress because SSH.NET's remote
                // overloads require IPAddress arguments (the server sees the bind).
                var remote = new ForwardedPortRemote(Resolve(bind), boundPort,
                    Resolve(spec.DestinationHost), (uint)spec.DestinationPort);
                return new SshForwardedPortHandle(remote, spec.Kind, bind, () => remote.BoundPort, () => remote.IsStarted, log);
            case ForwardKind.Dynamic:
                var dynamic = new ForwardedPortDynamic(bind, boundPort);
                return new SshForwardedPortHandle(dynamic, spec.Kind, bind, () => dynamic.BoundPort, () => dynamic.IsStarted, log);
            default:
                throw new ArgumentException($"unknown forward kind {spec.Kind}", nameof(spec));
        }
    }

    /// <summary>Resolves a literal IP locally; only a hostname needs DNS.</summary>
    private static IPAddress Resolve(string host)
        => IPAddress.TryParse(host, out var ip) ? ip : Dns.GetHostAddresses(host)[0];
}

/// <summary>
/// Owns the lifecycle of all forwards for one connection (0.1.34 T2): attach,
/// start, track OS-assigned ports, and stop in reverse order before the client
/// is torn down. Failed forwards are either fatal (ExitOnForwardFailure=yes) or
/// reported and skipped — never silently ignored.
/// </summary>
internal sealed class ForwardingManager
{
    private readonly IForwardedPortFactory _factory;
    private readonly Action<DiagnosticLevel, string> _log;
    private readonly List<IForwardedPortHandle> _ports = [];

    /// <summary>Creates a manager with an injectable port factory (test seam).</summary>
    /// <param name="factory">Port object factory.</param>
    /// <param name="log">Diagnostic sink (level 1/2).</param>
    internal ForwardingManager(IForwardedPortFactory factory, Action<DiagnosticLevel, string> log)
    {
        _factory = factory;
        _log = log;
    }

    /// <summary>Started forwards, in start order (used by tests and diagnostics).</summary>
    internal IReadOnlyList<IForwardedPortHandle> Ports => _ports;

    /// <summary>
    /// Attaches and starts every configured forward. Local ports start before
    /// remote ports before dynamic ports, matching declaration-group order.
    /// </summary>
    /// <param name="client">A connected SSH client.</param>
    /// <param name="profile">Connection profile carrying the forward specs.</param>
    internal void Start(SshClient client, SessionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(profile);

        foreach (var spec in profile.LocalForwards.Concat(profile.RemoteForwards).Concat(profile.DynamicForwards))
        {
            var handle = _factory.Create(spec, profile.GatewayPorts, _log);
            handle.Attach(client);
            try
            {
                handle.Start();
            }
            catch (Exception ex) when (ex is SshException or SocketException or InvalidOperationException or System.Security.SecurityException)
            {
                _log(DiagnosticLevel.Basic,
                    $"forward {spec.Kind} {spec.BindHost}:{spec.BoundPort} failed: {ex.GetType().Name}: {ex.Message}");
                if (profile.ExitOnForwardFailure)
                {
                    Stop(); // roll back forwards already started for this session
                    throw;
                }
                continue; // failed forwards are not tracked; client disconnects cleanly
            }

            _ports.Add(handle);
            var destination = spec.Kind == ForwardKind.Dynamic
                ? string.Empty
                : $" -> {spec.DestinationHost}:{spec.DestinationPort}";
            _log(DiagnosticLevel.Basic,
                $"forward {spec.Kind} listening on {spec.BindHost}:{handle.BoundPort}{destination}");
        }
    }

    /// <summary>
    /// Stops all tracked forwards in reverse start order. Exceptions are logged
    /// and swallowed: teardown must never mask the original disconnect reason or
    /// throw from <see cref="SshNetSession.DisposeAsync"/>.
    /// </summary>
    internal void Stop()
    {
        for (var i = _ports.Count - 1; i >= 0; i--)
        {
            try
            {
                _ports[i].Stop();
            }
            catch (Exception ex) when (ex is SshException or SocketException or InvalidOperationException or ObjectDisposedException)
            {
                _log(DiagnosticLevel.Basic,
                    $"forward {_ports[i].Kind} stop error: {ex.GetType().Name}: {ex.Message}");
            }
        }
        _ports.Clear();
    }
}
