using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.34 T2: offline forwarding lifecycle tests. Port objects are constructed
/// (no sockets) and lifecycle is exercised through an injected factory seam, so
/// no live SSH server is needed. Live round-trips are RigProbe scenarios (T5).
/// </summary>
public sealed class ForwardingTests
{
    /// <summary>Happy: the real factory maps each spec kind to the right SSH.NET port type.</summary>
    [Fact]
    public void Factory_MapsSpecsToPorts()
    {
        var factory = new ForwardedPortFactory();
        void Log(DiagnosticLevel _, string __) { }

        var local = factory.Create(new ForwardSpec
        {
            Kind = ForwardKind.Local,
            BindHost = "127.0.0.1",
            BoundPort = 8080,
            DestinationHost = "127.0.0.1",
            DestinationPort = 22
        }, false, Log);
        Assert.Equal(ForwardKind.Local, local.Kind);
        Assert.Equal("127.0.0.1", local.BoundHost);
        Assert.Equal(8080u, local.BoundPort);
        Assert.False(local.IsStarted);

        var remote = factory.Create(new ForwardSpec
        {
            Kind = ForwardKind.Remote,
            BindHost = "127.0.0.1",
            BoundPort = 9000,
            DestinationHost = "127.0.0.1",
            DestinationPort = 80
        }, false, Log);
        Assert.Equal(ForwardKind.Remote, remote.Kind);
        Assert.Equal(9000u, remote.BoundPort);

        var dynamic = factory.Create(new ForwardSpec
        {
            Kind = ForwardKind.Dynamic,
            BindHost = string.Empty,
            BoundPort = 1080
        }, false, Log);
        Assert.Equal(ForwardKind.Dynamic, dynamic.Kind);
        Assert.Equal(1080u, dynamic.BoundPort);
    }

    /// <summary>Happy: -g maps an empty bind to all interfaces; default is loopback.</summary>
    [Fact]
    public void Factory_GatewayBindPolicy()
    {
        var factory = new ForwardedPortFactory();
        void Log(DiagnosticLevel _, string __) { }
        var spec = new ForwardSpec { Kind = ForwardKind.Dynamic, BoundPort = 1080 };

        Assert.Equal("127.0.0.1", factory.Create(spec, false, Log).BoundHost);
        Assert.Equal("0.0.0.0", factory.Create(spec, true, Log).BoundHost);
    }

    /// <summary>Happy: forwards start in group order and stop in reverse; port 0 is reported.</summary>
    [Fact]
    public void Manager_StartAndStop_OrderAndBoundPort()
    {
        var events = new List<string>();
        var handles = new List<FakeHandle>();
        var factory = new FakeFactory(spec =>
        {
            var h = new FakeHandle(spec.Kind, 0, spec.BindHost, events);
            handles.Add(h);
            return h;
        });
        var lines = new List<string>();
        var manager = new ForwardingManager(factory, (_, m) => lines.Add(m));
        var profile = new SessionProfile
        {
            LocalForwards = [Spec(ForwardKind.Local, 1234)],
            RemoteForwards = [Spec(ForwardKind.Remote, 2345)],
            DynamicForwards = [Spec(ForwardKind.Dynamic, 3456)],
        };

        manager.Start(NewClient(), profile);

        Assert.Equal(["attach:Local:0", "start:Local:0", "attach:Remote:0", "start:Remote:0",
            "attach:Dynamic:0", "start:Dynamic:0"], events);
        Assert.Equal(3, manager.Ports.Count);
        Assert.Contains("listening on :0", lines[0], StringComparison.Ordinal); // OS-assigned port read back

        manager.Stop();
        Assert.Equal(["stop:Dynamic:0", "stop:Remote:0", "stop:Local:0"], events.Skip(6));
        Assert.Empty(manager.Ports);
        manager.Stop(); // idempotent: never throws on second teardown
    }

    /// <summary>Unhappy: ExitOnForwardFailure=yes rolls back started forwards and rethrows.</summary>
    [Fact]
    public void Manager_ExitOnForwardFailure_RollsBack()
    {
        var events = new List<string>();
        var index = 0;
        var factory = new FakeFactory(_ => ++index == 1
            ? new FakeHandle(ForwardKind.Local, 8080, "", events)
            : new FakeHandle(ForwardKind.Remote, 8081, "", events, startError: new InvalidOperationException("bind refused")));
        var manager = new ForwardingManager(factory, (_, _) => { });
        var profile = new SessionProfile
        {
            ExitOnForwardFailure = true,
            LocalForwards = [Spec(ForwardKind.Local, 8080)],
            RemoteForwards = [Spec(ForwardKind.Remote, 8081)],
        };

        Assert.Throws<InvalidOperationException>(() => manager.Start(NewClient(), profile));

        Assert.Equal(["start:Local:8080", "start:Remote:8081", "stop:Local:8080"], events.Where(e => !e.StartsWith("attach", StringComparison.Ordinal)));
        Assert.Empty(manager.Ports);
    }

    /// <summary>Unhappy: without ExitOnForwardFailure a refused forward is reported and skipped.</summary>
    [Fact]
    public void Manager_FailedForward_SkippedByDefault()
    {
        var lines = new List<string>();
        var factory = new FakeFactory(spec => new FakeHandle(spec.Kind, 8081, "", [],
            startError: spec.Kind == ForwardKind.Remote ? new InvalidOperationException("bind refused") : null));
        var manager = new ForwardingManager(factory, (_, m) => lines.Add(m));
        var profile = new SessionProfile
        {
            LocalForwards = [Spec(ForwardKind.Local, 8080)],
            RemoteForwards = [Spec(ForwardKind.Remote, 8081)],
        };

        manager.Start(NewClient(), profile);

        Assert.Single(manager.Ports);
        Assert.Equal(ForwardKind.Local, manager.Ports[0].Kind);
        Assert.Contains("bind refused", lines[1], StringComparison.Ordinal);
    }

    /// <summary>Happy: a throwing Stop is logged and swallowed — teardown must not throw.</summary>
    [Fact]
    public void Manager_Stop_SwallowsErrors()
    {
        var lines = new List<string>();
        var factory = new FakeFactory(spec => new FakeHandle(spec.Kind, 8080, "", [],
            stopError: new InvalidOperationException("stop failed")));
        var manager = new ForwardingManager(factory, (_, m) => lines.Add(m));
        manager.Start(NewClient(), new SessionProfile { LocalForwards = [Spec(ForwardKind.Local, 8080)] });

        manager.Stop();

        Assert.Empty(manager.Ports);
        Assert.Contains("stop failed", lines[1], StringComparison.Ordinal);
    }

    /// <summary>Helper: constructs a disconnected client purely to satisfy the attach seam.</summary>
    private static SshClient NewClient()
        => new(new ConnectionInfo("host.invalid", 22, "u", new PasswordAuthenticationMethod("u", "p")));

    /// <summary>Helper: creates a spec with an explicit bind for assertions.</summary>
    private static ForwardSpec Spec(ForwardKind kind, int port) => new()
    {
        Kind = kind,
        BindHost = string.Empty,
        BoundPort = port,
        DestinationHost = kind == ForwardKind.Dynamic ? string.Empty : "127.0.0.1",
        DestinationPort = kind == ForwardKind.Dynamic ? 0 : 22,
    };

    /// <summary>Test double: records lifecycle calls and can fail Start/Stop on demand.</summary>
    private sealed class FakeHandle : IForwardedPortHandle
    {
        private readonly List<string> _events;
        private readonly Exception? _startError;
        private readonly Exception? _stopError;

        internal FakeHandle(ForwardKind kind, uint boundPort, string bindHost, List<string> events,
            Exception? startError = null, Exception? stopError = null)
        {
            Kind = kind;
            BoundPort = boundPort;
            BoundHost = bindHost;
            _events = events;
            _startError = startError;
            _stopError = stopError;
        }

        /// <summary>Gets kind.</summary>
        public ForwardKind Kind { get; }
        /// <summary>Gets bound host.</summary>
        public string BoundHost { get; }
        /// <summary>Gets bound port.</summary>
        public uint BoundPort { get; }
        /// <summary>Gets or sets is started.</summary>
        public bool IsStarted { get; private set; }
        /// <summary>Attach.</summary>
        /// <param name="client">The client.</param>
        public void Attach(SshClient client) => _events.Add($"attach:{Kind}:{BoundPort}");
        /// <summary>Start.</summary>
        public void Start()
        {
            _events.Add($"start:{Kind}:{BoundPort}");
            if (_startError is not null) throw _startError;
            IsStarted = true;
        }
        /// <summary>Stop.</summary>
        public void Stop()
        {
            _events.Add($"stop:{Kind}:{BoundPort}");
            if (_stopError is not null) throw _stopError;
            IsStarted = false;
        }
    }

    /// <summary>Test double: creates handles from a caller-supplied function.</summary>
    private sealed class FakeFactory : IForwardedPortFactory
    {
        private readonly Func<ForwardSpec, IForwardedPortHandle> _create;
        /// <summary>Initializes a new instance of the <see cref="FakeFactory"/> class.</summary>
        /// <param name="create">The create.</param>
        internal FakeFactory(Func<ForwardSpec, IForwardedPortHandle> create) => _create = create;
        /// <summary>Creates .</summary>
        /// <param name="spec">The spec.</param>
        /// <param name="gatewayPorts">The gateway ports.</param>
        /// <param name="log">The log.</param>
        /// <returns>The result.</returns>
        public IForwardedPortHandle Create(ForwardSpec spec, bool gatewayPorts, Action<DiagnosticLevel, string> log)
            => _create(spec);
    }
}
