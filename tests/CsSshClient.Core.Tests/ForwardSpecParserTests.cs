using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Models;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.34 T1: forward-spec grammar tests. Pure syntax/range validation — no
/// sockets, no DNS. Every happy case is paired with an unhappy case.
/// </summary>
public sealed class ForwardSpecParserTests
{
    /// <summary>Happy: implicit loopback bind, 3-field local/remote spec.</summary>
    [Theory]
    [InlineData("-L", ForwardKind.Local)]
    [InlineData("-R", ForwardKind.Remote)]
    public void LocalRemote_ThreeFields_NoBind(string flag, ForwardKind kind)
    {
        var o = Parse(flag, "8080:127.0.0.1:22", "u@h");
        var spec = Assert.Single(Specs(o, kind));
        Assert.Equal(string.Empty, spec.BindHost);
        Assert.Equal(8080, spec.BoundPort);
        Assert.Equal("127.0.0.1", spec.DestinationHost);
        Assert.Equal(22, spec.DestinationPort);
    }

    /// <summary>Happy: explicit bind, 4-field spec; order is preserved across repeats.</summary>
    [Fact]
    public void LocalRemote_ExplicitBind_AccumulatesInOrder()
    {
        var o = Parse("-L", "127.0.0.1:8080:localhost:22", "-L", "9090:example.com:80", "u@h");
        var specs = o.LocalForwards;
        Assert.Equal(2, specs.Count);
        Assert.Equal("127.0.0.1", specs[0].BindHost);
        Assert.Equal(8080, specs[0].BoundPort);
        Assert.Equal(string.Empty, specs[1].BindHost);
        Assert.Equal(9090, specs[1].BoundPort);
    }

    /// <summary>Happy: dynamic forward accepts [bind:]port; port 0 = OS-assigned.</summary>
    [Theory]
    [InlineData("1080")]
    [InlineData("127.0.0.1:1080")]
    [InlineData("0")]
    public void Dynamic_Parsed(string value)
    {
        var o = Parse("-D", value, "u@h");
        var spec = Assert.Single(o.DynamicForwards);
        Assert.Equal(ForwardKind.Dynamic, spec.Kind);
        Assert.Equal(string.Empty, spec.DestinationHost);
        Assert.Equal(0, spec.DestinationPort);
        var expectedPort = value.EndsWith("1080", StringComparison.Ordinal) ? 1080 : 0;
        Assert.Equal(expectedPort, spec.BoundPort);
    }

    /// <summary>Happy: -g and ExitOnForwardFailure map to profile metadata.</summary>
    [Fact]
    public void GatewayAndFailurePolicy_Mapped()
    {
        var o = Parse("-g", "-o", "ExitOnForwardFailure=yes", "-D", "1080", "u@h");
        Assert.True(o.GatewayPorts);
        Assert.True(o.ExitOnForwardFailure);
        var p = o.ToProfile();
        Assert.True(p.GatewayPorts);
        Assert.True(p.ExitOnForwardFailure);
        Assert.Single(p.DynamicForwards);
        Assert.False(Parse("u@h").GatewayPorts);
        Assert.False(Parse("u@h").ToProfile().ExitOnForwardFailure);
    }

    /// <summary>Unhappy: malformed local/remote specs fail fast with a reason.</summary>
    [Theory]
    [InlineData("-L", "8080:host", "expected [bind:]port:host:hostport")]
    [InlineData("-R", "127.0.0.1:8080:host:80:extra", "expected [bind:]port:host:hostport")]
    [InlineData("-L", "abc:host:80", "invalid listen port")]
    [InlineData("-L", "8080:host:0", "invalid destination port")]
    [InlineData("-R", "8080::80", "empty destination host")]
    [InlineData("-L", "65536:host:80", "invalid listen port")]
    [InlineData("-L", ":host:80", "invalid listen port")]
    public void LocalRemote_Unhappy(string flag, string spec, string expected)
    {
        var error = Bad(flag, spec, "u@h");
        Assert.Contains(expected, error);
    }

    /// <summary>Unhappy: dynamic specs reject extra fields and bad ports.</summary>
    [Theory]
    [InlineData("1080:host:80", "invalid dynamic forward")]
    [InlineData("abc", "invalid listen port")]
    [InlineData("65536", "invalid listen port")]
    public void Dynamic_Unhappy(string spec, string expected)
        => Assert.Contains(expected, Bad("-D", spec, "u@h"));

    /// <summary>Unhappy: ambiguous binds (IPv6/digits/whitespace) never mis-parse.</summary>
    [Theory]
    [InlineData("[::1]:8080:host:80", "ambiguous bind address")]
    [InlineData("1.2.3.4:8080:host:80", null)]
    [InlineData("8080:8080:host:80", "ambiguous bind address")]
    [InlineData("bad bind:8080:host:80", "invalid bind address")]
    public void Bind_Validation(string spec, string? expected)
    {
        if (expected is null)
        {
            var parsed = Parse("-L", spec, "u@h");
            Assert.Equal("1.2.3.4", Assert.Single(parsed.LocalForwards).BindHost);
            return;
        }
        Assert.Contains(expected, Bad("-L", spec, "u@h"));
    }

    /// <summary>Unhappy: invalid ExitOnForwardFailure values are rejected.</summary>
    [Fact]
    public void ExitOnForwardFailure_Unhappy()
        => Assert.Contains("invalid ExitOnForwardFailure", Bad("-o", "ExitOnForwardFailure=maybe"));

    /// <summary>Parses expecting success (helper).</summary>
    private static CommandLineOptions Parse(params string[] args)
    {
        Assert.True(CommandLineParser.TryParse(args, out var options, out var error), error);
        Assert.Null(error);
        return options;
    }

    /// <summary>Parses expecting failure; returns the error message (helper).</summary>
    private static string Bad(params string[] args)
    {
        Assert.False(CommandLineParser.TryParse(args, out _, out var error));
        Assert.NotNull(error);
        return error!;
    }

    /// <summary>Selects specs for a kind from parsed options (helper).</summary>
    private static IReadOnlyList<ForwardSpec> Specs(CommandLineOptions o, ForwardKind kind) => kind switch
    {
        ForwardKind.Local => o.LocalForwards,
        ForwardKind.Remote => o.RemoteForwards,
        _ => o.DynamicForwards,
    };
}
