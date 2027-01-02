using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// Gate 4: session-tab lifecycle (docs/prompt/0.1.0/04 §2) — connect success/failure banner,
/// OSC title propagation, user disconnect, reconnect with a fresh bundle, and
/// idempotent disposal. Fake transport only.
/// </summary>
public sealed class TerminalViewModelTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "testbash", Name = "rig-session" };

    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Creates a VM plus its fakes; connect completes immediately by default.</summary>
    private static (TerminalViewModel Vm, FakeSessionFactory Factory, FakeDialogs Dialogs) Create()
    {
        var factory = new FakeSessionFactory();
        var dialogs = new FakeDialogs();
        return (new TerminalViewModel(Profile, factory, dialogs), factory, dialogs);
    }

    /// <summary>Successful connect flips IsConnected and uses the saved name as title.</summary>
    [AvaloniaFact]
    public async Task Connect_Success_SetsState()
    {
        var (vm, factory, _) = Create();
        await factory.Sessions[0].ConnectGate.Task;
        RunDispatcher();

        Assert.True(vm.IsConnected);
        Assert.Null(vm.DisconnectReason);
        Assert.Equal("rig-session", vm.Title);

        await vm.DisposeAsync();
    }

    /// <summary>Connect failure surfaces the banner instead of throwing.</summary>
    [AvaloniaFact]
    public async Task Connect_Failure_ShowsBanner()
    {
        var factory = new FakeSessionFactory
        {
            Created = s => s.ConnectError = new InvalidOperationException("auth rejected")
        };
        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();

        Assert.False(vm.IsConnected);
        Assert.Contains("auth rejected", vm.DisconnectReason);

        await vm.DisposeAsync();
    }

    /// <summary>Auth callbacks route to the dialog port (host key + secret).</summary>
    [AvaloniaFact]
    public async Task AuthCallbacks_RouteToDialogs()
    {
        var (vm, factory, dialogs) = Create();
        RunDispatcher();
        var session = factory.Sessions[0];

        var decision = await session.VerifyHostKeyCallback!(
            new HostKeyVerificationRequest("rig", 22, "ssh-ed25519", "SHA256:x", false, null));
        var secret = await session.PromptSecretCallback!("Passphrase:", true);

        Assert.Equal(HostKeyDecision.AcceptAndSave, decision);
        Assert.Equal("secret", secret);
        Assert.Equal(("Passphrase:", true), Assert.Single(dialogs.Prompts));

        await vm.DisposeAsync();
    }

    /// <summary>Remote disconnect raises the banner on the UI thread.</summary>
    [AvaloniaFact]
    public async Task RemoteDisconnect_ShowsBanner()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();

        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();

        Assert.False(vm.IsConnected);
        Assert.Equal("Connection reset by peer.", vm.DisconnectReason);

        await vm.DisposeAsync();
    }

    /// <summary>OSC title updates the tab header.</summary>
    [AvaloniaFact]
    public async Task OscTitle_UpdatesTabHeader()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();

        factory.Sessions[0].Emit(System.Text.Encoding.UTF8.GetBytes("\x1b]0;vim ~/file\x07"));
        RunDispatcher();

        Assert.Equal("vim ~/file", vm.Title);

        await vm.DisposeAsync();
    }

    /// <summary>User disconnect disposes the transport, keeps the tab, offers reconnect.</summary>
    [AvaloniaFact]
    public async Task Disconnect_User_DisposesTransport_KeepsTab()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();

        await vm.DisconnectCommand.ExecuteAsync(null);

        Assert.True(factory.Sessions[0].Disposed);
        Assert.False(vm.IsConnected);
        Assert.Equal("Disconnected by user.", vm.DisconnectReason);

        await vm.DisposeAsync();
    }

    /// <summary>Reconnect builds a fresh bundle, raises BridgeChanged, reconnects.</summary>
    [AvaloniaFact]
    public async Task Reconnect_CreatesFreshBundle_RaisesBridgeChanged()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();
        factory.Sessions[0].Drop("closed");
        RunDispatcher();

        var oldBridge = vm.Bridge;
        var raised = 0;
        vm.BridgeChanged += () => raised++;

        await vm.ReconnectCommand.ExecuteAsync(null);
        RunDispatcher();

        Assert.Equal(2, factory.Sessions.Count);
        Assert.True(factory.Sessions[0].Disposed);
        Assert.NotSame(oldBridge, vm.Bridge);
        Assert.Equal(1, raised);
        Assert.True(vm.IsConnected);
        Assert.Null(vm.DisconnectReason);

        await vm.DisposeAsync();
    }

    /// <summary>Reconnect is a no-op while connected.</summary>
    [AvaloniaFact]
    public async Task Reconnect_WhileConnected_NoOp()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();

        await vm.ReconnectCommand.ExecuteAsync(null);

        Assert.Single(factory.Sessions);

        await vm.DisposeAsync();
    }

    /// <summary>DisposeAsync is idempotent and disposes bridge + session.</summary>
    [AvaloniaFact]
    public async Task Dispose_Idempotent()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();

        await vm.DisposeAsync();
        await vm.DisposeAsync();

        Assert.True(factory.Sessions[0].Disposed);

        // Late session events must not resurrect state after disposal.
        factory.Sessions[0].Drop("late");
        RunDispatcher();
        Assert.False(vm.IsConnected);
    }

    /// <summary>DisposeAsync tolerates a reconnect CTS already disposed by its cycle.</summary>
    [AvaloniaFact]
    public async Task Dispose_AlreadyDisposedReconnectCts_StillCleansUp()
    {
        var (vm, factory, _) = Create();
        RunDispatcher();
        var field = typeof(TerminalViewModel).GetField(
            "_reconnectCts",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        using var cts = new CancellationTokenSource();
        cts.Dispose();
        field!.SetValue(vm, cts);

        var error = await Record.ExceptionAsync(async () => await vm.DisposeAsync());

        Assert.Null(error);
        Assert.True(factory.Sessions[0].Disposed);
    }
}
