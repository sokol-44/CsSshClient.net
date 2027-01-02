using CsSshClient.Desktop.ViewModels;
using Xunit;

namespace CsSshClient.Desktop.Tests;

/// <summary>Tests for shutdown async.</summary>
public sealed class ShutdownAsyncTests
{
    /// <summary>Shutdown Async Completes When Tab Dispose Yields.</summary>
    /// <returns>The result.</returns>
    [Fact]
    public async Task ShutdownAsync_Completes_WhenTabDisposeYields()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        vm.Tabs.Clear();
        vm.Tabs.Add(new YieldingTab());

        var task = Task.Run(() => vm.ShutdownAsync(), TestContext.Current.CancellationToken);
        var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)) == task;

        Assert.True(completed, "ShutdownAsync deadlocked or hung when tab dispose yielded.");
        await task;
    }

    /// <summary>Shutdown Async Completes When Blocked On Caller Thread.</summary>
    [Fact]
    public void ShutdownAsync_Completes_WhenBlockedOnCallerThread()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        vm.Tabs.Clear();
        vm.Tabs.Add(new YieldingTab());

        // Simulates the app-exit pattern: blocking wait on a worker thread.
#pragma warning disable VSTHRD002 // intentional app-exit wait pattern under test
        var ex = Record.Exception(() => Task.Run(() => vm.ShutdownAsync(), TestContext.Current.CancellationToken).Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
#pragma warning restore VSTHRD002

        Assert.Null(ex);
    }

    /// <summary>Tests for yielding tab.</summary>
    private sealed class YieldingTab : TabItemViewModel
    {
        /// <summary>Initializes a new instance of the <see cref="YieldingTab"/> class.</summary>
        public YieldingTab()
        {
            Title = "yielding";
        }

        /// <summary>Disposes test resources.</summary>
        /// <returns>The result.</returns>
        public override async ValueTask DisposeAsync()
        {
            await Task.Yield();
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
            await base.DisposeAsync().ConfigureAwait(false);
        }
    }
}
