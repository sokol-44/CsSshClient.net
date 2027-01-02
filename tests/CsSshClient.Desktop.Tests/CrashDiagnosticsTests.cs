using System.Text;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.40 T4: crash reporting and runtime-stage contract. Report writes real
/// files into a temp directory (never the repo), install is idempotent, and
/// the VMs publish <c>tabs.*</c>/<c>connect.*</c>/<c>terminal.*</c> stages.
/// </summary>
public sealed class CrashDiagnosticsTests
{
    /// <summary>Report writes a complete dump synchronously and refreshes dump-latest.</summary>
    [AvaloniaFact]
    public void Report_WritesDumpAndLatest()
    {
        var dir = NewTempDirectory();
        try
        {
            var exception = new InvalidOperationException("report-message-77aa");
            var first = CrashDiagnostics.Report("ui", exception, isTerminating: false, dir);
            Assert.NotNull(first);
            Assert.True(File.Exists(first));

            var text = File.ReadAllText(first!);
            Assert.Contains("crash_type=System.InvalidOperationException", text);
            Assert.Contains("report-message-77aa", text);
            Assert.Contains("stage=dump.trigger:ui", text);
            Assert.Contains("crash_terminating=False", text);

            var second = CrashDiagnostics.Report("task", exception, isTerminating: false, dir);
            Assert.NotNull(second);
            Assert.NotEqual(first, second);
            Assert.Equal(File.ReadAllText(second!), File.ReadAllText(Path.Combine(dir, "dump-latest.txt")));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>Install registers once; a second call is a no-op.</summary>
    [Fact]
    public void Install_IsIdempotent()
    {
        var options = new CommandLineOptions { CrashDump = true };
        Assert.True(CrashDiagnostics.Install(options));
        Assert.False(CrashDiagnostics.Install(options));
    }

    /// <summary>Tab new/select/close update the stage with the expected prefixes.</summary>
    [AvaloniaFact]
    public async Task RuntimeStage_TracksTabLifecycle()
    {
        RuntimeStage.Reset();
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        Assert.StartsWith("tabs.select:", RuntimeStage.Current, StringComparison.Ordinal);

        vm.NewConnectionTabCommand.Execute(null);
        Assert.StartsWith("tabs.select:", RuntimeStage.Current, StringComparison.Ordinal);
        Assert.Equal(2, vm.Tabs.Count);

        // Close a non-selected tab: closing the selected one reselects a
        // neighbor (tabs.select), which would mask the close stage.
        await vm.CloseTabCommand.ExecuteAsync(vm.Tabs[0]);
        Assert.StartsWith("tabs.close:", RuntimeStage.Current, StringComparison.Ordinal);
    }

    /// <summary>A completed connect publishes connect.start then terminal.attach.</summary>
    [AvaloniaFact]
    public async Task RuntimeStage_TracksConnectAndAttach()
    {
        RuntimeStage.Reset();
        var profile = new SessionProfile { Host = "example.test", Port = 2222, Username = "alice" };
        var factory = new FakeSessionFactory();
        var vm = new TerminalViewModel(profile, factory, new FakeDialogs());
        try
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("terminal.attach", RuntimeStage.Current);
        }
        finally
        {
            await vm.DisposeAsync();
        }
    }

    /// <summary>Stage setter ignores blanks and Reset restores startup.</summary>
    [Fact]
    public void RuntimeStage_SetAndReset()
    {
        RuntimeStage.Set("connect.start:u@h:22");
        Assert.Equal("connect.start:u@h:22", RuntimeStage.Current);
        RuntimeStage.Set("  ");
        Assert.Equal("connect.start:u@h:22", RuntimeStage.Current);
        RuntimeStage.Reset();
        Assert.Equal("startup", RuntimeStage.Current);
    }

    /// <summary>0.1.40 T6: the finalizer loop honours its bound and never blocks.</summary>
    [Fact]
    public void ForceTaskFinalizers_IsBounded()
    {
        Assert.Equal(0, CrashDiagnostics.ForceTaskFinalizers(0));
        Assert.Equal(0, CrashDiagnostics.ForceTaskFinalizers(-5));

        var started = Environment.TickCount64;
        var passes = CrashDiagnostics.ForceTaskFinalizers(2);
        var elapsed = Environment.TickCount64 - started;

        Assert.InRange(passes, 1, 2);
        // Two passes plus the 100 ms settle sleep stay far below the 1 s budget.
        Assert.True(elapsed < 5_000, $"finalizer loop took {elapsed} ms");
    }

    /// <summary>0.2.41: managed thread dump always records thread-pool metadata.</summary>
#if DEBUG
    [Fact]
    public void ManagedThreadDumper_AppendsThreadPoolState()
    {
        var builder = new StringBuilder();

        ManagedThreadDumper.AppendManagedThreads(builder);

        var text = builder.ToString();
        Assert.Contains("--- Managed threads ---", text);
        Assert.Contains("threadpool_threads=", text);
        Assert.Contains("threadpool_pending=", text);
    }
#endif

    /// <summary>0.1.40 T6: scheduling a test crash publishes its own stage.</summary>
    [Fact]
    public void ScheduleTestCrash_SetsStage()
    {
        RuntimeStage.Reset();
        // Task kind is the only one that cannot kill the test process; the
        // delay is long enough that nothing fires before the assertion.
        CrashDiagnostics.ScheduleTestCrash(TestCrashKind.Task, TimeSpan.FromMinutes(5));
        Assert.Equal("test-crash.task", RuntimeStage.Current);
    }

    /// <summary>Unique temp directory for dump tests.</summary>
    private static string NewTempDirectory()
        => Path.Combine(Path.GetTempPath(), "lsc-crash-test-" + Guid.NewGuid().ToString("N"));

    /// <summary>Best-effort temp cleanup.</summary>
    private static void Cleanup(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort temp cleanup.
        }
    }
}
