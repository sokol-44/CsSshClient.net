using CsSshClient.Core.CommandLine;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.34 T3: proxy `-o` option parsing. Password is deliberately NOT a CLI
/// option (argv is world-readable); it is prompted at connect time.
/// </summary>
public sealed class ProxyOptionTests
{
    /// <summary>Happy: all four proxy keys parse, canonicalize, and map to a profile.</summary>
    [Fact]
    public void ProxyOptions_ParsedAndMapped()
    {
        var o = Ok("-o", "Proxy=Socks5", "-o", "ProxyHost=proxy.example", "-o", "ProxyPort=1080",
            "-o", "ProxyUser=proxyuser", "u@h");
        Assert.Equal("socks5", o.Proxy);
        Assert.Equal("proxy.example", o.ProxyHost);
        Assert.Equal(1080, o.ProxyPort);
        Assert.Equal("proxyuser", o.ProxyUser);

        var p = o.ToProfile();
        Assert.Equal("socks5", p.Proxy);
        Assert.Equal("proxy.example", p.ProxyHost);
        Assert.Equal(1080, p.ProxyPort);
        Assert.Equal("proxyuser", p.ProxyUser);
    }

    /// <summary>Happy: proxy type names are case-insensitive and canonicalized.</summary>
    [Theory]
    [InlineData("SOCKS4", "socks4")]
    [InlineData("SoCkS5", "socks5")]
    [InlineData("HTTP", "http")]
    public void ProxyType_Canonicalized(string value, string expected)
        => Assert.Equal(expected, Ok("-o", $"Proxy={value}", "-o", "ProxyHost=h", "-o", "ProxyPort=1080", "u@h").Proxy);

    /// <summary>Happy: default profile has no proxy.</summary>
    [Fact]
    public void Proxy_DefaultNone()
    {
        var p = Ok("u@h").ToProfile();
        Assert.Equal("none", p.Proxy);
        Assert.Null(p.ProxyHost);
        Assert.Equal(0, p.ProxyPort);
        Assert.Null(p.ProxyUser);
    }

    /// <summary>Unhappy: unknown proxy types and out-of-range ports fail fast.</summary>
    [Theory]
    [InlineData("Proxy=Socks6", "invalid Proxy")]
    [InlineData("Proxy=", "expected Key=Value")]
    [InlineData("ProxyHost= ", "empty ProxyHost")]
    public void ProxyOptions_Unhappy(string pair, string expected)
        => Assert.Contains(expected, Bad("-o", pair, "u@h"));

    /// <summary>Unhappy: proxy port is strictly 1-65535.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    public void ProxyPort_Unhappy(string value)
        => Assert.Contains("invalid ProxyPort", Bad("-o", "Proxy=Socks5", "-o", $"ProxyPort={value}", "u@h"));

    /// <summary>Unhappy: enabled proxy without host or port is rejected before TCP.</summary>
    [Fact]
    public void ProxyOptions_MissingParts()
    {
        Assert.Contains("ProxyHost is required", Bad("-o", "Proxy=Socks5", "u@h"));
        Assert.Contains("ProxyPort is required", Bad("-o", "Proxy=Socks5", "-o", "ProxyHost=h", "u@h"));
    }

    /// <summary>Unhappy: partial config without Proxy= is rejected (never silently ignored).</summary>
    [Fact]
    public void ProxyParts_WithoutType_Rejected()
    {
        Assert.Contains("require -o Proxy=", Bad("-o", "ProxyHost=h", "u@h"));
        Assert.Contains("require -o Proxy=", Bad("-o", "ProxyPort=1080", "u@h"));
        Assert.Contains("require -o Proxy=", Bad("-o", "ProxyUser=u", "u@h"));
    }

    /// <summary>Secret gate: -o ProxyPassword= is unsupported; password cannot reach argv/profile.</summary>
    [Fact]
    public void ProxyPassword_NotAnOption()
    {
        Assert.Contains("unsupported option key", Bad("-o", "ProxyPassword=secret", "u@h"));
        Assert.Equal(0, typeof(Core.Models.SessionProfile).GetProperties()
            .Count(p => p.Name.Contains("Password", StringComparison.OrdinalIgnoreCase)
                     || p.Name.Contains("Passphrase", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Parses expecting success (helper).</summary>
    private static CommandLineOptions Ok(params string[] args)
    {
        Assert.True(CommandLineParser.TryParse(args, out var options, out var error), error);
        Assert.Null(error);
        return options;
    }

    /// <summary>Parses expecting failure and returns the message (helper).</summary>
    private static string Bad(params string[] args)
    {
        Assert.False(CommandLineParser.TryParse(args, out _, out var error));
        Assert.NotNull(error);
        return error!;
    }
}
