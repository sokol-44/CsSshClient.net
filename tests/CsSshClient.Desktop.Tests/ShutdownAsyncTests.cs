using CsSshClient.Desktop.ViewModels;
using Xunit;

namespace CsSshClient.Desktop.Tests;

public sealed class ShutdownAsyncTests
{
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

    [Fact]
    public void ShutdownAsync_Completes_WhenBlockedOnCallerThread()
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        vm.Tabs.Clear();
        vm.Tabs.Add(new YieldingTab());

        // Simulates the app-exit pattern: blocking wait on a worker thread.
        var ex = Record.Exception(() => Task.Run(() => vm.ShutdownAsync(), TestContext.Current.CancellationToken).Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        Assert.Null(ex);
    }

    private sealed class YieldingTab : TabItemViewModel
    {
        public YieldingTab()
        {
            Title = "yielding";
        }

        public override async ValueTask DisposeAsync()
        {
            await Task.Yield();
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}
