using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.36: Advanced options validation and profile round-trip. Pure VM tests —
/// no window is created, so dialog behavior is covered by the commit-time build.
/// </summary>
public sealed class AdvancedOptionsViewModelTests
{
    /// <summary>Creates a form over in-memory storage and its advanced-options VM.</summary>
    private static (QuickConnectViewModel Form, AdvancedOptionsViewModel Dialog, FakeStorage Storage) Create()
    {
        var storage = new FakeStorage();
        var form = new QuickConnectViewModel(storage);
        return (form, new AdvancedOptionsViewModel(form), storage);
    }

    /// <summary>Apply commits compression, keepalive, proxy and forwards into the saved profile.</summary>
    [Fact]
    public async Task Apply_CommitsNonSecretFieldsToProfile()
    {
        var (form, dialog, storage) = Create();
        form.Host = "rig";
        form.Username = "u";

        dialog.Compression = "zlib";
        dialog.KeepAliveEnabled = true;
        dialog.KeepAliveInterval = 42;
        dialog.Proxy = "socks5";
        dialog.ProxyHost = "proxy.example";
        dialog.ProxyPort = 1080;
        dialog.ProxyUser = "puser";
        dialog.ProxyJump = "jump.example:2222";
        dialog.GatewayPorts = true;
        dialog.ExitOnForwardFailure = true;
        dialog.AddForwardCommand.Execute(null);
        dialog.Forwards[0].Kind = "Local";
        dialog.Forwards[0].Spec = "8080:127.0.0.1:80";

        Assert.True(dialog.Apply(), dialog.ValidationError);
        await form.SaveProfileCommand.ExecuteAsync(null);

        var saved = Assert.Single(storage.Profiles);
        Assert.Equal("zlib", saved.Compression);
        Assert.Equal(42, saved.KeepAliveInterval);
        Assert.Equal("socks5", saved.Proxy);
        Assert.Equal("proxy.example", saved.ProxyHost);
        Assert.Equal(1080, saved.ProxyPort);
        Assert.Equal("puser", saved.ProxyUser);
        Assert.Equal("jump.example:2222", saved.ProxyJump);
        Assert.True(saved.GatewayPorts);
        Assert.True(saved.ExitOnForwardFailure);
        var forward = Assert.Single(saved.LocalForwards);
        Assert.Equal(8080, forward.BoundPort);
        Assert.Equal("127.0.0.1", forward.DestinationHost);
    }

    /// <summary>A malformed forward blocks Apply and leaves the form untouched.</summary>
    [Fact]
    public void InvalidForward_BlocksApplyWithoutFormMutation()
    {
        var (form, dialog, _) = Create();
        dialog.Compression = "zlib";
        dialog.AddForwardCommand.Execute(null);
        dialog.Forwards[0].Spec = "not-a-forward";

        Assert.False(dialog.Apply());
        Assert.Contains("forward", dialog.ValidationError, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("zlib@openssh.com", form.Compression);
    }

    /// <summary>A malformed ProxyJump chain blocks Apply.</summary>
    [Fact]
    public void InvalidProxyJump_BlocksApply()
    {
        var (_, dialog, _) = Create();
        dialog.ProxyJump = "a,b,c,d"; // parser cap is 3 hops

        Assert.False(dialog.Apply());
        Assert.Contains("ProxyJump", dialog.ValidationError, StringComparison.Ordinal);
    }

    /// <summary>Proxy metadata without a type/host/port is rejected (no silent half-config).</summary>
    [Fact]
    public void ProxyWithoutType_Rejected()
    {
        var (_, dialog, _) = Create();
        dialog.ProxyHost = "proxy.example";

        Assert.False(dialog.Apply());
        Assert.Contains("ProxyHost", dialog.ValidationError, StringComparison.Ordinal);
    }

    /// <summary>Disabling keepalives writes 0; re-enabling restores the finite default.</summary>
    [Fact]
    public void KeepAliveToggle_MapsToZeroAndDefault()
    {
        var (form, dialog, _) = Create();
        dialog.KeepAliveEnabled = false;
        Assert.True(dialog.Apply());
        Assert.Equal(0, form.KeepAliveInterval);

        var reopened = new AdvancedOptionsViewModel(form);
        Assert.False(reopened.KeepAliveEnabled);
        reopened.KeepAliveEnabled = true;
        Assert.True(reopened.Apply());
        Assert.Equal(15, form.KeepAliveInterval);
    }

    /// <summary>New GUI profiles start with compression on.</summary>
    [Fact]
    public async Task NewForm_DefaultsCompressionOn()
    {
        var (form, _, storage) = Create();
        form.Host = "rig";
        form.Username = "u";

        await form.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal("zlib@openssh.com", Assert.Single(storage.Profiles).Compression);
    }

    /// <summary>Persisted forwards round-trip back into editable spec rows.</summary>
    [Fact]
    public void Forwards_RoundTripIntoEditableRows()
    {
        var (form, dialog, _) = Create();
        dialog.AddForwardCommand.Execute(null);
        dialog.Forwards[0].Kind = "Dynamic";
        dialog.Forwards[0].Spec = "1080";
        Assert.True(dialog.Apply());

        var reopened = new AdvancedOptionsViewModel(form);
        var row = Assert.Single(reopened.Forwards);
        Assert.Equal("Dynamic", row.Kind);
        Assert.Equal("1080", row.Spec);

        reopened.RemoveForwardCommand.Execute(row);
        Assert.Empty(reopened.Forwards);
    }
}
