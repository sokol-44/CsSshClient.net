using CsSshClient.Core.Models;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.34 T4: offline ProxyJump chain tests. Connection and forward creation are
/// injected; no SSH server is contacted. The composed hop order, per-hop profile
/// isolation, destination rewrite and reverse teardown are asserted directly.
/// </summary>
public sealed class ProxyJumpConnectorTests
{
    /// <summary>Happy: single hop forwards to the target; destination-only config is not copied.</summary>
    [Fact]
    public async Task SingleHop_RewritesTargetAndIsolatesHop()
    {
        var profiles = new List<SessionProfile>();
        var events = new List<string>();
        var connector = NewConnector(profiles, events);
        var profile = Destination("alice@jump.example:2222");

        var effective = await connector.ConnectAsync(profile, TestContext.Current.CancellationToken);

        var hop = Assert.Single(profiles);
        Assert.Equal("jump.example", hop.Host);
        Assert.Equal(2222, hop.Port);
        Assert.Equal("alice", hop.Username);
        Assert.Equal("none", hop.Proxy);          // destination proxy not applied to hop
        Assert.Null(hop.ProxyJump);              // no recursive jump
        Assert.Empty(hop.LocalForwards);          // destination forwards not applied to hop
        Assert.Equal(["k1"], hop.IdentityFiles); // keys are needed to authenticate the hop

        Assert.Single(connector.Clients);
        Assert.Single(connector.Forwards);
        Assert.Equal(["start:target.example:22"], events);
        Assert.Equal("127.0.0.1", effective.Host);
        Assert.Equal(40000, effective.Port);
        Assert.Null(effective.ProxyJump);
        Assert.Equal("none", effective.Proxy);
        Assert.Equal("u", effective.Username);    // destination user preserved
    }

    /// <summary>Happy: two hops walk in order; each forward carries the NEXT hop.</summary>
    [Fact]
    public async Task TwoHops_ForwardToNextHopThenTarget()
    {
        var profiles = new List<SessionProfile>();
        var events = new List<string>();
        var connector = NewConnector(profiles, events);

        var effective = await connector.ConnectAsync(Destination("j1.example,bob@j2.example:2222"), TestContext.Current.CancellationToken);

        Assert.Equal(2, profiles.Count);
        Assert.Equal("j1.example", profiles[0].Host);
        Assert.Equal(22, profiles[0].Port);
        Assert.Equal("u", profiles[0].Username); // omitted hop user falls back to destination user
        Assert.Equal("127.0.0.1", profiles[1].Host);
        Assert.Equal(40000, profiles[1].Port);   // hop 2 connects through hop 1's forward
        Assert.Equal("bob", profiles[1].Username);
        Assert.Equal(["start:j2.example:2222", "start:target.example:22"], events);
        Assert.Equal(40001, effective.Port);
        Assert.Equal(2, connector.Forwards.Count);
    }

    /// <summary>Happy: teardown stops forwards in reverse order and releases hop clients.</summary>
    [Fact]
    public async Task Dispose_StopsForwardsInReverse()
    {
        var profiles = new List<SessionProfile>();
        var events = new List<string>();
        var connector = NewConnector(profiles, events);
        await connector.ConnectAsync(Destination("j1.example,j2.example"), TestContext.Current.CancellationToken);

        connector.Dispose();
        connector.Dispose(); // idempotent

        Assert.Equal(["start:j2.example:22", "start:target.example:22",
            "stop:target.example:22", "stop:j2.example:22"], events);
        Assert.Empty(connector.Forwards);
        Assert.Empty(connector.Clients);
    }

    /// <summary>Unhappy: invalid chains fail before any connection is attempted.</summary>
    [Fact]
    public async Task InvalidChain_FailsBeforeConnect()
    {
        var profiles = new List<SessionProfile>();
        var connector = NewConnector(profiles, []);
        await Assert.ThrowsAsync<ArgumentException>(()
            => connector.ConnectAsync(Destination("j1.example,j2.example,j1.example"), TestContext.Current.CancellationToken));
        Assert.Empty(profiles);
        Assert.Empty(connector.Clients);
    }

    /// <summary>Unhappy: a mid-chain failure tears down the hops already established.</summary>
    [Fact]
    public async Task MidChainFailure_CleansUp()
    {
        var events = new List<string>();
        var calls = 0;
        var connector = new ProxyJumpConnector(
            (p, _) =>
            {
                calls++;
                if (calls == 2) throw new InvalidOperationException("hop 2 refused");
                return Task.FromResult(NewClient(p));
            },
            (_, host, port) => new FakeForward(host, port, 40000u, events),
            (_, _) => { });

        await Assert.ThrowsAsync<InvalidOperationException>(()
            => connector.ConnectAsync(Destination("j1.example,j2.example"), TestContext.Current.CancellationToken));

        // The one started forward is stopped during partial-chain cleanup.
        Assert.Equal(["start:j2.example:22", "stop:j2.example:22"], events);
        Assert.Empty(connector.Forwards);
        Assert.Empty(connector.Clients);
    }

    /// <summary>Helper: destination profile with deliberately conflicting proxy/forward config.</summary>
    private static SessionProfile Destination(string jump) => new()
    {
        Host = "target.example",
        Port = 22,
        Username = "u",
        IdentityAgent = "none",
        IdentityFiles = ["k1"],
        ProxyJump = jump,
        Proxy = "http",
        ProxyHost = "proxy.example",
        ProxyPort = 3128,
        LocalForwards = [new ForwardSpec { Kind = ForwardKind.Local, BoundPort = 8080 }],
    };

    /// <summary>Helper: connector with deterministic fake hop clients and forward ports.</summary>
    private static ProxyJumpConnector NewConnector(List<SessionProfile> profiles, List<string> events)
    {
        var nextPort = 40000u;
        return new ProxyJumpConnector(
            (p, _) =>
            {
                profiles.Add(p);
                return Task.FromResult(NewClient(p));
            },
            (_, host, port) => new FakeForward(host, port, nextPort++, events),
            (_, _) => { });
    }

    /// <summary>Helper: constructs an offline SshClient for the connect seam.</summary>
    private static SshClient NewClient(SessionProfile p)
        => new(new ConnectionInfo(p.Host, p.Port, p.Username, new PasswordAuthenticationMethod(p.Username, "p")));

    /// <summary>Test double: records Start/Stop with the forward destination.</summary>
    private sealed class FakeForward : IJumpForward
    {
        private readonly string _host;
        private readonly uint _port;
        private readonly uint _assigned;
        private readonly List<string> _events;

        /// <summary>Initializes a new instance of the <see cref="FakeForward"/> class.</summary>
        /// <param name="host">The host.</param>
        /// <param name="port">The port.</param>
        /// <param name="assigned">The assigned.</param>
        /// <param name="events">The events.</param>
        internal FakeForward(string host, uint port, uint assigned, List<string> events)
        {
            _host = host;
            _port = port;
            _assigned = assigned;
            _events = events;
        }

        public uint BoundPort => _assigned;
        /// <summary>Start.</summary>
        public void Start() => _events.Add($"start:{_host}:{_port}");
        /// <summary>Stop.</summary>
        public void Stop() => _events.Add($"stop:{_host}:{_port}");
    }
}
