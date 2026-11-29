using LightSshClient.Core.CommandLine;

namespace LightSshClient.Core.Tests;

/// <summary>
/// 0.1.6 T4: -o KeepAlive / ConnectTimeout parsing (strict ranges, fail-fast),
/// precedence into ToProfile, and backward-compatible profile defaults.
/// </summary>
public sealed class KeepAliveTimeoutOptionTests
{
    /// <summary>Valid values parse and flow into the profile.</summary>
    [Theory]
    [InlineData("KeepAlive=0", 0, 10)]
    [InlineData("KeepAlive=30", 30, 10)]
    [InlineData("KeepAlive=3600", 3600, 10)]
    [InlineData("ConnectTimeout=1", 15, 1)]
    [InlineData("ConnectTimeout=60", 15, 60)]
    public void ValidOptions_FlowToProfile(string option, int keepAlive, int timeout)
    {
        Assert.True(CommandLineParser.TryParse(["-o", option, "user@host"], out var options, out var error), error);
        var profile = options.ToProfile();
        Assert.Equal(keepAlive, profile.KeepAliveInterval);
        Assert.Equal(timeout, profile.ConnectTimeout);
    }

    /// <summary>Out-of-range / non-numeric values fail with exit-2 semantics.</summary>
    [Theory]
    [InlineData("KeepAlive=-1")]
    [InlineData("KeepAlive=3601")]
    [InlineData("KeepAlive=abc")]
    [InlineData("KeepAlive=")]
    [InlineData("ConnectTimeout=0")]
    [InlineData("ConnectTimeout=3601")]
    [InlineData("ConnectTimeout=1.5")]
    public void InvalidOptions_FailFast(string option)
    {
        Assert.False(CommandLineParser.TryParse(["-o", option, "host"], out _, out var error));
        Assert.NotNull(error);
    }

    /// <summary>Later -o wins (0.1.3 precedence rule preserved).</summary>
    [Fact]
    public void LaterOption_Wins()
    {
        Assert.True(CommandLineParser.TryParse(
            ["-o", "KeepAlive=5", "-o", "KeepAlive=20", "-o", "ConnectTimeout=3", "-o", "ConnectTimeout=9", "host"],
            out var options, out _));
        Assert.Equal(20, options.KeepAliveInterval);
        Assert.Equal(9, options.ConnectTimeout);
    }

    /// <summary>No options: profile defaults stay 15 s keepalive / 10 s timeout.</summary>
    [Fact]
    public void Defaults_Unchanged()
    {
        Assert.True(CommandLineParser.TryParse(["host"], out var options, out _));
        Assert.Null(options.KeepAliveInterval);
        Assert.Null(options.ConnectTimeout);
        var profile = options.ToProfile();
        Assert.Equal(15, profile.KeepAliveInterval);
        Assert.Equal(10, profile.ConnectTimeout);
        Assert.False(profile.AutoReconnect);
    }
}