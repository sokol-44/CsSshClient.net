using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using LightSshClient.Core.Services;
using LightSshClient.Desktop.Services;
using LightSshClient.Desktop.ViewModels;
using LightSshClient.Ssh;

namespace LightSshClient.Desktop.Tests;

/// <summary>
/// 0.1.2 T4: diagnostics window VM + env bootstrap (docs/project-prompts/0.1.2-debug.md §1/§3).
/// Ring-buffer bound, batched flush, level selector routed through
/// SshDiagnostics, sink detach on dispose, LIGHTSSH_DEBUG parsing.
/// DebugLog is process-wide static — each test restores defaults in finally.
/// </summary>
public sealed class DiagnosticsViewModelTests
{
    /// <summary>Restores hub defaults after a test body (static-state hygiene).</summary>
    private static void WithHub(Action body)
    {
        try { body(); }
        finally
        {
            SshDiagnostics.Disable();
            DebugLog.Reset();
        }
    }

    /// <summary>LIGHTSSH_DEBUG=1|2|3 enables the matching level; anything else stays Off.</summary>
    [AvaloniaFact]
    public void Bootstrap_ParsesEnvStrictly() => WithHub(() =>
    {
        foreach (var (value, expected) in new (string?, DiagnosticLevel)[]
        {
            ("1", DiagnosticLevel.Basic),
            ("2", DiagnosticLevel.Detailed),
            ("3", DiagnosticLevel.Trace),
            (null, DiagnosticLevel.Off),
            ("0", DiagnosticLevel.Off),
            ("true", DiagnosticLevel.Off),
            (" 2", DiagnosticLevel.Off),
            ("4", DiagnosticLevel.Off),
            ("garbage", DiagnosticLevel.Off),
        })
        {
            DebugLog.Reset();
            DiagnosticsBootstrap.ApplyFromEnvironment(value);
            Assert.Equal(expected, DebugLog.Level);
        }
    });

    /// <summary>Emitted lines land in the buffer after a flush, with debugN prefix.</summary>
    [AvaloniaFact]
    public void Sink_BatchesLines_WithPrefix() => WithHub(() =>
    {
        using var vm = new DiagnosticsViewModel();
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        DebugLog.Emit(DiagnosticLevel.Basic, "connect host:22");
        DebugLog.Emit(DiagnosticLevel.Trace, "packet detail");

        // Nothing before the flush (batched, not per-line).
        Assert.Empty(vm.Lines);
        vm.Flush();
        Assert.Equal(["debug1: connect host:22", "debug3: packet detail"], vm.Lines);
    });

    /// <summary>The ring buffer keeps only the newest MaxLines entries.</summary>
    [AvaloniaFact]
    public void RingBuffer_BoundedToMaxLines() => WithHub(() =>
    {
        using var vm = new DiagnosticsViewModel();
        SshDiagnostics.Enable(DiagnosticLevel.Basic);
        for (var i = 0; i < DiagnosticsViewModel.MaxLines + 250; i++)
        {
            DebugLog.Emit(DiagnosticLevel.Basic, $"line {i}");
        }
        vm.Flush();

        Assert.Equal(DiagnosticsViewModel.MaxLines, vm.Lines.Count);
        Assert.Equal("debug1: line 250", vm.Lines[0]); // oldest 250 dropped
        Assert.Equal($"debug1: line {DiagnosticsViewModel.MaxLines + 249}", vm.Lines[^1]);
    });

    /// <summary>Clear empties the visible buffer and pending lines.</summary>
    [AvaloniaFact]
    public void Clear_EmptiesBufferAndPending() => WithHub(() =>
    {
        using var vm = new DiagnosticsViewModel();
        SshDiagnostics.Enable(DiagnosticLevel.Basic);
        DebugLog.Emit(DiagnosticLevel.Basic, "before");
        vm.Flush();
        DebugLog.Emit(DiagnosticLevel.Basic, "pending");

        vm.ClearCommand.Execute(null);
        vm.Flush(); // pending was cleared too
        Assert.Empty(vm.Lines);
    });

    /// <summary>Level selector routes through SshDiagnostics (hub + SSH.NET wiring).</summary>
    [AvaloniaFact]
    public void LevelSelector_RoutesThroughFacade() => WithHub(() =>
    {
        using var vm = new DiagnosticsViewModel();
        vm.SelectedLevel = 2;
        Assert.Equal(DiagnosticLevel.Detailed, DebugLog.Level);
        vm.SelectedLevel = 0;
        Assert.Equal(DiagnosticLevel.Off, DebugLog.Level);
    });

    /// <summary>Dispose detaches the sink (no lines after close) and is idempotent.</summary>
    [AvaloniaFact]
    public void Dispose_DetachesSink_Idempotent() => WithHub(() =>
    {
        var vm = new DiagnosticsViewModel();
        SshDiagnostics.Enable(DiagnosticLevel.Basic);
        vm.Dispose();
        vm.Dispose(); // second dispose is a no-op

        DebugLog.Emit(DiagnosticLevel.Basic, "after-close");
        vm.Flush();
        Assert.Empty(vm.Lines);
    });

    /// <summary>Constructor adopts the current hub level (window opened after env bootstrap).</summary>
    [AvaloniaFact]
    public void Constructor_AdoptsCurrentLevel() => WithHub(() =>
    {
        SshDiagnostics.Enable(DiagnosticLevel.Trace);
        using var vm = new DiagnosticsViewModel();
        Assert.Equal(3, vm.SelectedLevel);
    });

    /// <summary>MainWindow VM raises DiagnosticsRequested; the View owns the window.</summary>
    [AvaloniaFact]
    public void OpenDiagnostics_RaisesRequestEvent() => WithHub(() =>
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        var raised = 0;
        vm.DiagnosticsRequested += () => raised++;
        vm.OpenDiagnosticsCommand.Execute(null);
        Assert.Equal(1, raised);
    });

    /// <summary>The 100 ms timer flushes pending lines without an explicit Flush call.</summary>
    [AvaloniaFact]
    public async Task Timer_FlushesAutomatically()
    {
        try
        {
            using var vm = new DiagnosticsViewModel();
            SshDiagnostics.Enable(DiagnosticLevel.Basic);
            DebugLog.Emit(DiagnosticLevel.Basic, "timed");

            // Pump the headless dispatcher until the timer tick lands (bounded).
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (vm.Lines.Count == 0 && DateTime.UtcNow < deadline)
            {
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(20, TestContext.Current.CancellationToken);
            }
            Assert.Equal(["debug1: timed"], vm.Lines);
        }
        finally
        {
            SshDiagnostics.Disable();
            DebugLog.Reset();
        }
    }
}
