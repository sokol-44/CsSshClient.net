using LightSshClient.Core.Models;

namespace LightSshClient.Ssh.Tests;

/// <summary>
/// 0.1.6 T4: profile keepalive/connect-timeout plumbing into ConnectionInfo
/// (offline seam: BuildConnectionInfo). Live keepalive behavior is asserted by
/// RigProbe keepalive-interval; timeout override by connect-timeout-override.
/// </summary>
[Collection("SshDebugLog")]
public sealed class KeepAliveTimeoutPlumbingTests
{
    /// <summary>ConnectTimeout flows into ConnectionInfo.Timeout.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(3600)]
    public async Task ConnectTimeout_FlowsToConnectionInfo(int seconds)
    {
        await using var session = new SshNetSession();
        var profile = new SessionProfile { Host = "h", Username = "u", ConnectTimeout = seconds };
        var ci = session.BuildConnectionInfo(profile);
        Assert.Equal(TimeSpan.FromSeconds(seconds), ci.Timeout);
    }

    /// <summary>Hand-edited JSON values are clamped defensively (1–3600).</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(99999, 3600)]
    public async Task ConnectTimeout_Clamped(int configured, int expected)
    {
        await using var session = new SshNetSession();
        var profile = new SessionProfile { Host = "h", Username = "u", ConnectTimeout = configured };
        Assert.Equal(TimeSpan.FromSeconds(expected), session.BuildConnectionInfo(profile).Timeout);
    }

    /// <summary>Default profile keeps the historical 10 s connect timeout.</summary>
    [Fact]
    public async Task DefaultProfile_KeepsTenSeconds()
    {
        await using var session = new SshNetSession();
        var ci = session.BuildConnectionInfo(new SessionProfile { Host = "h", Username = "u" });
        Assert.Equal(TimeSpan.FromSeconds(10), ci.Timeout);
    }
}