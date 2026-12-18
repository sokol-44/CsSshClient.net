using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.6 T5: opt-in auto-reconnect — backoff cycle on transport drop, Cancel,
/// trust-failure exclusion (never automate TOFU/auth decisions), default-off.
/// ReconnectDelay seam keeps tests fast (no real-second waits).
/// </summary>
public sealed class AutoReconnectTests
{
    private static readonly SessionProfile Profile = new()
    {
        Host = "rig",
        Username = "testbash",
        Name = "rig-session",
        AutoReconnect = true
    };

    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Creates a connected VM whose reconnect delays complete on demand.</summary>
    private static (TerminalViewModel Vm, FakeSessionFactory Factory, List<TaskCompletionSource> Delays) Create(SessionProfile? profile = null)
    {
        var factory = new FakeSessionFactory();
        var delays = new List<TaskCompletionSource>();
        var vm = new TerminalViewModel(profile ?? Profile, factory, new FakeDialogs())
        {
            // Each countdown tick parks on a TCS the test releases explicitly.
            ReconnectDelay = (_, _) =>
            {
                var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                lock (delays) delays.Add(tcs);
                return tcs.Task;
            }
        };
        RunDispatcher();
        return (vm, factory, delays);
    }

    /// <summary>Releases all pending countdown ticks and drains the dispatcher.</summary>
    private static async Task Tick(List<TaskCompletionSource> delays)
    {
        TaskCompletionSource[] pending;
        lock (delays)
        {
            pending = delays.ToArray();
            delays.Clear();
        }

        foreach (var t in pending) t.TrySetResult();
        await Task.Yield();
        RunDispatcher();
        await Task.Yield();
        RunDispatcher();
    }

    /// <summary>Transport drop with AutoReconnect: countdown banner, then reconnect succeeds.</summary>
    [AvaloniaFact]
    public async Task TransportDrop_ReconnectsAfterBackoff()
    {
        var (vm, factory, delays) = Create();
        Assert.True(vm.IsConnected);

        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();
        Assert.True(vm.IsReconnecting);
        Assert.Contains("Reconnecting in", vm.DisconnectReason);

        await Tick(delays); // 1 s countdown elapses → attempt
        Assert.True(vm.IsConnected);
        Assert.False(vm.IsReconnecting);
        Assert.Null(vm.DisconnectReason);
        Assert.Equal(2, factory.Sessions.Count); // fresh bundle

        await vm.DisposeAsync();
    }

    /// <summary>Failed attempt backs off 1→2 s; second attempt succeeds.</summary>
    [AvaloniaFact]
    public async Task FailedAttempt_BacksOffThenRetries()
    {
        var (vm, factory, delays) = Create();
        var attempt = 0;
        factory.Created = s =>
        {
            attempt++;
            if (attempt == 1)
            {
                // First reconnect attempt fails with a transport error (retryable).
                s.ConnectError = new IOException("network unreachable");
            }
        };

        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();
        await Tick(delays); // attempt 1 fails
        Assert.False(vm.IsConnected);
        Assert.True(vm.IsReconnecting);

        await Tick(delays); // 2 s countdown tick 1
        await Tick(delays); // 2 s countdown tick 2 → attempt 2 succeeds
        Assert.True(vm.IsConnected);
        Assert.Equal(3, factory.Sessions.Count);

        await vm.DisposeAsync();
    }

    /// <summary>Auth failure during a reconnect attempt stops the cycle (manual only).</summary>
    [AvaloniaFact]
    public async Task AuthFailure_StopsCycle()
    {
        var (vm, factory, delays) = Create();
        factory.Created = s => s.ConnectError = new InvalidOperationException("Authentication failed");

        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();
        await Tick(delays); // attempt fails with auth error

        Assert.False(vm.IsConnected);
        Assert.False(vm.IsReconnecting); // cycle stopped, no further countdown
        Assert.Contains("Authentication failed", vm.DisconnectReason);

        await vm.DisposeAsync();
    }

    /// <summary>Cancel aborts the countdown; manual Reconnect stays available.</summary>
    [AvaloniaFact]
    public async Task Cancel_AbortsCycle()
    {
        var (vm, factory, delays) = Create();
        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();
        Assert.True(vm.IsReconnecting);

        vm.CancelReconnectCommand.Execute(null);
        await Tick(delays);
        Assert.False(vm.IsReconnecting);
        Assert.False(vm.IsConnected);
        Assert.Equal("Connection reset by peer.", vm.DisconnectReason);
        Assert.Single(factory.Sessions); // no attempt was made

        await vm.DisposeAsync();
    }

    /// <summary>Default profile (AutoReconnect=false): drop shows the plain banner only.</summary>
    [AvaloniaFact]
    public async Task DefaultOff_NoAutoReconnect()
    {
        var (vm, factory, delays) = Create(new SessionProfile { Host = "rig", Username = "testbash" });
        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();

        Assert.False(vm.IsReconnecting);
        Assert.Equal("Connection reset by peer.", vm.DisconnectReason);
        Assert.Empty(delays);

        await vm.DisposeAsync();
    }

    /// <summary>Trust-failure reason classifier: host-key/auth/cancel never auto-reconnect.</summary>
    [Theory]
    [InlineData("Host key mismatch for rig.", true)]
    [InlineData("Authentication failed.", true)]
    [InlineData("Passphrase prompt was cancelled.", true)]
    [InlineData("Connection reset by peer.", false)]
    [InlineData("Connection closed.", false)]
    public void TrustFailure_Classification(string reason, bool expected)
        => Assert.Equal(expected, TerminalViewModel.IsTrustFailure(reason));

    /// <summary>Disposal during countdown ends the cycle without resurrecting state.</summary>
    [AvaloniaFact]
    public async Task Dispose_DuringCountdown_StopsCleanly()
    {
        var (vm, factory, delays) = Create();
        factory.Sessions[0].Drop("Connection reset by peer.");
        RunDispatcher();
        Assert.True(vm.IsReconnecting);

        await vm.DisposeAsync();
        await Tick(delays);
        Assert.False(vm.IsReconnecting);
        Assert.False(vm.IsConnected);
    }
}