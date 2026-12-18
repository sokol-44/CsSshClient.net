using System.Text.Json;
using CsSshClient.Core.Models;
using CsSshClient.Core.Services;
using Renci.SshNet;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.34 T3: proxy-aware <see cref="ConnectionInfo"/> tests. All calls are
/// offline — no TCP connect occurs. Secret audit verifies the proxy password
/// never reaches diagnostics or persisted profile JSON.
/// </summary>
[Collection("SshDebugLog")]
public sealed class ProxyConnectionTests
{
    /// <summary>Happy: proxy metadata and prompted password reach SSH.NET's ConnectionInfo.</summary>
    [Fact]
    public async Task ProxyConnectionInfo_CarriesMetadataAndPassword()
    {
        const string password = "PROXY-SECRET-SENTINEL-4f8a";
        var session = new SshNetSession
        {
            PromptSecretCallback = (_, _) => Task.FromResult<string?>(password)
        };
        var profile = ProxyProfile("socks5", 1080);

        var prompted = await session.PromptProxyPasswordAsync(profile);
        var info = session.BuildConnectionInfo(profile, prompted);

        Assert.Equal(password, prompted);
        Assert.Equal(ProxyTypes.Socks5, info.ProxyType);
        Assert.Equal("proxy.example", info.ProxyHost);
        Assert.Equal(1080, info.ProxyPort);
        Assert.Equal("proxyuser", info.ProxyUsername);
        Assert.Equal(password, info.ProxyPassword);
    }

    /// <summary>Happy: no proxy keeps the previous direct-connection behavior.</summary>
    [Fact]
    public void DirectConnection_Unchanged()
    {
        var session = new SshNetSession();
        var info = session.BuildConnectionInfo(new SessionProfile
        {
            Host = "h",
            Port = 22,
            Username = "u",
            IdentityAgent = "none"
        });
        Assert.Equal(ProxyTypes.None, info.ProxyType);
        Assert.Null(info.ProxyHost);
        Assert.Equal(0, info.ProxyPort);
    }

    /// <summary>Happy: all four proxy names map to the verified SSH.NET enum values.</summary>
    [Theory]
    [InlineData("socks4", ProxyTypes.Socks4)]
    [InlineData("socks5", ProxyTypes.Socks5)]
    [InlineData("http", ProxyTypes.Http)]
    [InlineData("SOCKS5", ProxyTypes.Socks5)]
    [InlineData("none", ProxyTypes.None)]
    public void ProxyNames_MapToSshNet(string name, ProxyTypes expected)
    {
        var session = new SshNetSession();
        var profile = new SessionProfile
        {
            Host = "h",
            Port = 22,
            Username = "u",
            IdentityAgent = "none",
            Proxy = name,
            ProxyHost = "proxy.example",
            ProxyPort = 1080
        };
        Assert.Equal(expected, session.BuildConnectionInfo(profile).ProxyType);
    }

    /// <summary>Unhappy: hand-edited profiles fail before TCP, never silently downgrade.</summary>
    [Fact]
    public void InvalidProxyProfile_ThrowsBeforeConnect()
    {
        var session = new SshNetSession();
        Assert.Throws<ArgumentException>(() => session.BuildConnectionInfo(new SessionProfile
        {
            Host = "h",
            Username = "u",
            IdentityAgent = "none",
            Proxy = "bogus"
        }));
        Assert.Throws<ArgumentException>(() => session.BuildConnectionInfo(new SessionProfile
        {
            Host = "h",
            Username = "u",
            IdentityAgent = "none",
            Proxy = "socks5"
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.BuildConnectionInfo(new SessionProfile
        {
            Host = "h",
            Username = "u",
            IdentityAgent = "none",
            Proxy = "socks5",
            ProxyHost = "proxy.example",
            ProxyPort = 70000
        }));
    }

    /// <summary>Secret audit: password appears in neither diagnostics nor profile JSON.</summary>
    [Fact]
    public async Task ProxyPassword_NeverLoggedOrPersisted()
    {
        const string password = "PROXY-SECRET-SENTINEL-9c21";
        var lines = new List<string>();
        void Sink(int _, string message) { lock (lines) lines.Add(message); }
        DebugLog.AddSink(Sink);
        try
        {
            DebugLog.Level = DiagnosticLevel.Detailed;
            var session = new SshNetSession
            {
                PromptSecretCallback = (_, _) => Task.FromResult<string?>(password)
            };
            var profile = ProxyProfile("http", 3128);
            var prompted = await session.PromptProxyPasswordAsync(profile);
            _ = session.BuildConnectionInfo(profile, prompted);

            Assert.Equal(0, lines.Count(l => l.Contains(password, StringComparison.Ordinal)));
            var json = JsonSerializer.Serialize(profile);
            Assert.DoesNotContain(password, json, StringComparison.Ordinal);
            Assert.DoesNotContain("proxyPassword", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            DebugLog.RemoveSink(Sink);
            DebugLog.Reset();
        }
    }

    /// <summary>Happy: the masked prompt is invoked only when a proxy is configured.</summary>
    [Fact]
    public async Task Prompt_OnlyForProxy()
    {
        var calls = 0;
        var session = new SshNetSession
        {
            PromptSecretCallback = (prompt, isPassword) =>
            {
                Assert.True(isPassword);
                Assert.Contains("Proxy password", prompt, StringComparison.Ordinal);
                calls++;
                return Task.FromResult<string?>("p");
            }
        };
        Assert.Null(await session.PromptProxyPasswordAsync(new SessionProfile { Host = "h", Username = "u" }));
        Assert.Equal(0, calls);
        Assert.Equal("p", await session.PromptProxyPasswordAsync(ProxyProfile("socks4", 1080)));
        Assert.Equal(1, calls);
    }

    /// <summary>Helper: profile with a complete proxy configuration.</summary>
    private static SessionProfile ProxyProfile(string type, int port) => new()
    {
        Host = "target.example",
        Port = 22,
        Username = "u",
        IdentityAgent = "none",
        Proxy = type,
        ProxyHost = "proxy.example",
        ProxyPort = port,
        ProxyUser = "proxyuser",
    };
}
