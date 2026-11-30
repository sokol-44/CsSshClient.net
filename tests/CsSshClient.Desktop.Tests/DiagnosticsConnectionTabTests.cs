using Avalonia.Headless.XUnit;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.36: Diagnostics "Connection" tab shows configured-only session metadata,
/// hides without a terminal, and never exposes secrets or unreadable values.
/// </summary>
public sealed class DiagnosticsConnectionTabTests
{
    /// <summary>A terminal selection populates the tab from the profile.</summary>
    [AvaloniaFact]
    public async Task TerminalSelection_ShowsConfiguredFields()
    {
        var profile = new SessionProfile
        {
            Host = "rig",
            Port = 2222,
            Username = "u",
            Compression = "zlib",
            KeepAliveInterval = 0,
            ConnectTimeout = 12,
            Proxy = "socks5",
            ProxyHost = "proxy.example",
            ProxyPort = 1080,
            ProxyUser = "puser",
            ProxyJump = "jump.example:2222",
            Ciphers = ["aes128-ctr"],
            LocalForwards = [new ForwardSpec
            {
                Kind = ForwardKind.Local,
                BoundPort = 8080,
                DestinationHost = "127.0.0.1",
                DestinationPort = 80,
            }],
        };
        var terminal = new TerminalViewModel(profile, new FakeSessionFactory(), new FakeDialogs(), new FakeStorage());
        var vm = new DiagnosticsViewModel(terminal);

        Assert.True(vm.HasConnectionInfo);
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Host" && f.Value == "rig:2222");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Username" && f.Value == "u");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Compression" && f.Value == "zlib");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Keepalive" && f.Value == "off");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Connect timeout" && f.Value == "12 s");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Proxy" && f.Value == "socks5 proxy.example:1080");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "ProxyJump" && f.Value == "jump.example:2222");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Local forwards"
            && f.Value == "8080:127.0.0.1:80");
        Assert.Contains(vm.ConnectionFields, f => f.Label == "Ciphers" && f.Value == "aes128-ctr");
        Assert.DoesNotContain(vm.ConnectionFields, f => f.Label.Contains("password", StringComparison.OrdinalIgnoreCase));

        vm.Dispose();
        await terminal.DisposeAsync();
    }

    /// <summary>A quick-connect selection hides the connection tab and clears fields.</summary>
    [Fact]
    public void FormSelection_HidesConnectionTab()
    {
        var form = new QuickConnectViewModel(new FakeStorage());
        var vm = new DiagnosticsViewModel(form);

        Assert.False(vm.HasConnectionInfo);
        Assert.Empty(vm.ConnectionFields);

        vm.Dispose();
    }

    /// <summary>Swapping to a non-terminal tab clears the previous snapshot.</summary>
    [AvaloniaFact]
    public async Task ClearingSnapshot_HidesTab()
    {
        var terminal = new TerminalViewModel(new SessionProfile { Host = "rig", Username = "u" },
            new FakeSessionFactory(), new FakeDialogs(), new FakeStorage());
        var vm = new DiagnosticsViewModel(terminal);
        Assert.True(vm.HasConnectionInfo);

        vm.SetConnectionSnapshot(null);
        Assert.False(vm.HasConnectionInfo);
        Assert.Empty(vm.ConnectionFields);

        vm.Dispose();
        await terminal.DisposeAsync();
    }
}
