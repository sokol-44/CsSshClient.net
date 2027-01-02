using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// Gate 4: tab-strip lifecycle (docs/prompt/0.1.0/04 §2) — new/close/cycle commands, the
/// form→terminal swap, and shutdown disposal. Runs headlessly with fake
/// storage/factory/dialogs (no network).
/// </summary>
public sealed class MainWindowViewModelTests
{
    /// <summary>Builds the root VM over fresh fakes.</summary>
    private static (MainWindowViewModel Vm, FakeStorage Storage, FakeSessionFactory Factory, FakeDialogs Dialogs) Create()
    {
        var storage = new FakeStorage();
        var factory = new FakeSessionFactory();
        var dialogs = new FakeDialogs();
        return (new MainWindowViewModel(storage, factory, dialogs), storage, factory, dialogs);
    }

    /// <summary>Drains posted dispatcher work so Post-based VM updates settle.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Startup shows exactly one quick-connect tab, selected.</summary>
    [AvaloniaFact]
    public void Startup_HasOneQuickConnectTab()
    {
        var (vm, _, _, _) = Create();

        Assert.Single(vm.Tabs);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
    }

    /// <summary>NewConnectionTab appends and selects; CloseTab removes.</summary>
    [AvaloniaFact]
    public async Task NewAndCloseTab_ManageCollection()
    {
        var (vm, _, _, _) = Create();

        vm.NewConnectionTabCommand.Execute(null);
        Assert.Equal(2, vm.Tabs.Count);
        Assert.Same(vm.Tabs[1], vm.SelectedTab);

        await vm.CloseTabCommand.ExecuteAsync(vm.SelectedTab);
        Assert.Single(vm.Tabs);
        Assert.Same(vm.Tabs[0], vm.SelectedTab);
    }

    /// <summary>Closing the last tab reopens a fresh connect form (never an empty window).</summary>
    [AvaloniaFact]
    public async Task CloseLastTab_ReopensQuickConnect()
    {
        var (vm, _, _, _) = Create();
        var first = vm.SelectedTab;

        await vm.CloseTabCommand.ExecuteAsync(first);

        Assert.Single(vm.Tabs);
        Assert.NotSame(first, vm.SelectedTab);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
    }

    /// <summary>0.1.36: --no-tabs hides the strip, forbids extra tabs, and closing restores a form.</summary>
    [AvaloniaFact]
    public async Task NoTabs_StaysSingleAndCloseRestoresForm()
    {
        var (vm, _, _, _) = Create();
        vm.ApplyStartupOptions(new CommandLineOptions { NoTabs = true });

        Assert.True(vm.NoTabs);
        Assert.False(vm.ShowTabs);
        vm.NewConnectionTabCommand.Execute(null);
        Assert.Single(vm.Tabs);

        await vm.CloseTabCommand.ExecuteAsync(vm.SelectedTab);
        Assert.Single(vm.Tabs);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
    }

    /// <summary>0.1.36: a manual disconnect in --no-tabs mode returns to the form (no implicit exit).</summary>
    [AvaloniaFact]
    public async Task NoTabs_ManualDisconnect_RestoresConnectForm()
    {
        var (vm, _, factory, _) = Create();
        vm.ApplyStartupOptions(new CommandLineOptions { NoTabs = true });
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        form.Host = "rig";
        form.Username = "u";
        await form.ConnectCommand.ExecuteAsync(null);
        RunDispatcher();

        var terminal = Assert.IsType<TerminalViewModel>(vm.SelectedTab);
        await terminal.DisconnectCommand.ExecuteAsync(null);
        RunDispatcher();

        Assert.Single(vm.Tabs);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab);
        Assert.True(factory.Sessions[0].Disposed);
        await vm.ShutdownAsync();
    }

    /// <summary>Connect swaps the form tab in place for a terminal tab at the same index.</summary>
    [AvaloniaFact]
    public async Task Connect_SwapsFormForTerminal_InPlace()
    {
        var (vm, _, factory, _) = Create();
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        form.Host = "rig";
        form.Username = "testbash";

        await form.ConnectCommand.ExecuteAsync(null);
        RunDispatcher();

        Assert.Single(vm.Tabs);
        var terminal = Assert.IsType<TerminalViewModel>(vm.SelectedTab);
        Assert.Equal("testbash@rig", terminal.Title);
        Assert.True(terminal.IsConnected);
        Assert.Single(factory.Sessions);

        await vm.ShutdownAsync();
    }

    /// <summary>Closing a terminal tab disposes its session exactly once.</summary>
    [AvaloniaFact]
    public async Task CloseTerminalTab_DisposesSession()
    {
        var (vm, _, factory, _) = Create();
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        form.Host = "rig";
        form.Username = "u";
        await form.ConnectCommand.ExecuteAsync(null);
        RunDispatcher();

        var terminal = (TerminalViewModel)vm.SelectedTab!;
        await vm.CloseTabCommand.ExecuteAsync(terminal);

        Assert.True(factory.Sessions[0].Disposed);
        Assert.IsType<QuickConnectViewModel>(vm.SelectedTab); // last-tab rule
    }

    /// <summary>CycleTab wraps forward and backward.</summary>
    [AvaloniaFact]
    public void CycleTab_Wraps()
    {
        var (vm, _, _, _) = Create();
        vm.NewConnectionTabCommand.Execute(null);
        vm.NewConnectionTabCommand.Execute(null);
        var (a, b, c) = (vm.Tabs[0], vm.Tabs[1], vm.Tabs[2]);

        vm.SelectedTab = a;
        vm.CycleTabCommand.Execute(null);
        Assert.Same(b, vm.SelectedTab);
        vm.CycleTabCommand.Execute(null);
        Assert.Same(c, vm.SelectedTab);
        vm.CycleTabCommand.Execute(null);
        Assert.Same(a, vm.SelectedTab); // wrap forward
        vm.CycleTabCommand.Execute("back");
        Assert.Same(c, vm.SelectedTab); // wrap backward
    }

    /// <summary>0.2.41: replaced-terminal cleanup observes and logs disposal failures.</summary>
    [AvaloniaFact]
    public async Task DisposeTerminalAsync_SwallowsCleanupFailure()
    {
        var factory = new FakeSessionFactory
        {
            Created = session => session.DisposeError = new IOException("cleanup boom")
        };
        var profile = new SessionProfile { Host = "rig", Username = "u", Name = "rig" };
        var terminal = new TerminalViewModel(profile, factory, new FakeDialogs());

        var error = await Record.ExceptionAsync(
            () => MainWindowViewModel.DisposeTerminalAsync(terminal));

        Assert.Null(error);
        Assert.True(Assert.Single(factory.Sessions).Disposed);
    }

    /// <summary>Shutdown disposes every open session.</summary>
    [AvaloniaFact]
    public async Task Shutdown_DisposesAllSessions()
    {
        var (vm, _, factory, _) = Create();
        var form = (QuickConnectViewModel)vm.SelectedTab!;
        form.Host = "rig";
        form.Username = "u";
        await form.ConnectCommand.ExecuteAsync(null);
        RunDispatcher();

        await vm.ShutdownAsync();

        Assert.Empty(vm.Tabs);
        Assert.All(factory.Sessions, s => Assert.True(s.Disposed));
    }
}
