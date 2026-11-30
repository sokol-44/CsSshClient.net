using CsSshClient.Core.Models;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.34 T4: <c>-o ProxyJump=</c> grammar, hop cap and loop detection. Pure
/// BCL parsing — no DNS, no sockets, no SSH.NET dependency.
/// </summary>
public sealed class ProxyJumpParserTests
{
    /// <summary>Happy: omitted user/port use OpenSSH defaults.</summary>
    [Fact]
    public void SingleHop_Defaults()
    {
        Assert.True(ProxyJumpParser.TryParse("jump.example", out var hops, out var error), error);
        var hop = Assert.Single(hops);
        Assert.Null(hop.Username);
        Assert.Equal("jump.example", hop.Host);
        Assert.Equal(22, hop.Port);
    }

    /// <summary>Happy: explicit user and port parse in traversal order.</summary>
    [Fact]
    public void MultiHop_Ordered()
    {
        Assert.True(ProxyJumpParser.TryParse("alice@j1.example:2222,bob@j2.example", out var hops, out var error), error);
        Assert.Equal(2, hops.Count);
        Assert.Equal("alice", hops[0].Username);
        Assert.Equal("j1.example", hops[0].Host);
        Assert.Equal(2222, hops[0].Port);
        Assert.Equal("bob", hops[1].Username);
        Assert.Equal(22, hops[1].Port);
    }

    /// <summary>Happy: null/empty spec means no jump (all existing profiles keep working).</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoSpec_NoHops(string? spec)
    {
        Assert.True(ProxyJumpParser.TryParse(spec, out var hops, out var error), error);
        Assert.Empty(hops);
    }

    /// <summary>Unhappy: malformed hops, bad ports, ambiguous IPv6, empty entries.</summary>
    [Theory]
    [InlineData("j1,,j2", "empty ProxyJump hop")]
    [InlineData("j1:0", "invalid ProxyJump port")]
    [InlineData("j1:70000", "invalid ProxyJump port")]
    [InlineData("j1:abc", "invalid ProxyJump port")]
    [InlineData("user@", "invalid ProxyJump hop")]
    [InlineData("[::1]:22", "ambiguous ProxyJump host")]
    public void Malformed_Rejected(string spec, string expected)
        => Assert.Contains(expected, Bad(spec));

    /// <summary>Unhappy: more than MaxHops and repeated hosts (loops) are rejected.</summary>
    [Fact]
    public void CapAndLoops_Rejected()
    {
        Assert.Contains("at most 3 hops", Bad("j1,j2,j3,j4"));
        Assert.Contains("loop", Bad("j1,j2,j1"));
        // Case-insensitive loop detection: DNS host names are not case-sensitive.
        Assert.Contains("loop", Bad("J1.example,u@J1.EXAMPLE"));
    }

    /// <summary>Parses expecting failure and returns the message (helper).</summary>
    private static string Bad(string spec)
    {
        Assert.False(ProxyJumpParser.TryParse(spec, out _, out var error));
        Assert.NotNull(error);
        return error!;
    }
}
