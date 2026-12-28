using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>Tests for initial pty size.</summary>
public sealed class InitialPtySizeTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "testbash", Name = "rig-session" };
    /// <summary>Run Dispatcher.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    [AvaloniaFact]
    /// <summary>Connect Waits For Viewport Ready Uses Real Bridge Size.</summary>
    /// <returns>The result.</returns>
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
    /// <summary>Connect No Viewport Signal Falls Back To Default Size.</summary>
    /// <returns>The result.</returns>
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

    [AvaloniaFact]
    /// <summary>Reconnect Uses Fresh Bundle And Real Viewport Size.</summary>
    /// <returns>The result.</returns>
    public async Task Reconnect_UsesFreshBundleAndRealViewportSize()
    {
        var gates = new Queue<TaskCompletionSource>([
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
        ]);
        var factory = new FakeSessionFactory
        {
            ViewportReadyFactory = () => gates.Peek().Task,
        };
        // First connect: release gate after first bridge reports real size.
        factory.Created = s =>
        {
            s.ConnectGate.TrySetResult();
        };

        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs());
        RunDispatcher();
        Assert.Equal(0, factory.Sessions[0].ConnectCount); // waiting for viewport

        vm.Bridge.NotifyViewportResized(132, 43, 1056, 688);
        gates.Dequeue().TrySetResult();
        await Task.Delay(100);
        RunDispatcher();

        Assert.Single(factory.Sessions);
        Assert.Equal((132u, 43u), factory.Sessions[0].LastInitialSize);
        Assert.True(vm.IsConnected);

        // Simulate transport drop, then reconnect.
        factory.Sessions[0].Drop("network lost");
        await Task.Delay(100);
        RunDispatcher();
        Assert.False(vm.IsConnected);

        // Reconnect command creates fresh bundle/session and waits for its viewport signal.
        var reconnectTask = vm.ReconnectCommand.ExecuteAsync(null);
        await Task.Delay(50);
        RunDispatcher();

        Assert.Equal(2, factory.Sessions.Count);
        Assert.NotSame(factory.Sessions[0], factory.Sessions[1]);
        Assert.Equal(0, factory.Sessions[1].ConnectCount); // waiting for new viewport

        vm.Bridge.NotifyViewportResized(140, 50, 1120, 800);
        gates.Dequeue().TrySetResult();
        await reconnectTask;
        RunDispatcher();

        Assert.Equal(1, factory.Sessions[1].ConnectCount);
        Assert.Equal((140u, 50u), factory.Sessions[1].LastInitialSize);
        Assert.True(vm.IsConnected);
        await vm.DisposeAsync();
    }
}
