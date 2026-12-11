using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

public sealed class InitialPtySizeTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "testbash", Name = "rig-session" };
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    [AvaloniaFact]
    public async Task Connect_WaitsForViewportReady_UsesRealBridgeSize()
    {
        var viewportReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var factory = new FakeSessionFactory
        {
            ViewportReadyFactory = () => viewportReady.Task,
            Created = s => s.ConnectGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
        };

        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();

        // VM is waiting for viewport; connect must not have happened yet.
        Assert.Equal(0, factory.Sessions[0].ConnectCount);

        // Simulate control arrange reporting real size.
        vm.Bridge.NotifyViewportResized(132, 43, 1056, 688);
        viewportReady.TrySetResult();

        // Let async continuation run and reach ConnectAsync.
        await Task.Delay(100);
        RunDispatcher();

        Assert.Equal(1, factory.Sessions[0].ConnectCount);
        Assert.Equal((132u, 43u), factory.Sessions[0].LastInitialSize);

        factory.Sessions[0].ConnectGate.TrySetResult();
        await Task.Delay(50);
        RunDispatcher();
        Assert.True(vm.IsConnected);
        await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task Connect_NoViewportSignal_FallsBackToDefaultSize()
    {
        var factory = new FakeSessionFactory(); // ViewportReadyFactory default => completed

        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        await Task.Delay(100);
        RunDispatcher();

        Assert.Equal(1, factory.Sessions[0].ConnectCount);
        Assert.Equal((80u, 24u), factory.Sessions[0].LastInitialSize);
        await vm.DisposeAsync();
    }
}
