using System.Text;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.6 T2/T3: search-bar state machine (toggle/close/term-edit/next/prev status)
/// and font zoom (clamp, reset, best-effort persistence) on the session tab VM.
/// Fake transport only; bytes are fed through the real bridge.
/// </summary>
public sealed class TerminalSearchZoomTests
{
    private static readonly SessionProfile Profile = new() { Host = "rig", Username = "testbash", Name = "rig-session", FontSize = 14.0 };

    /// <summary>Drains posted dispatcher work.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Creates a connected VM with optional storage; feeds sample output.</summary>
    private static (TerminalViewModel Vm, FakeSessionFactory Factory, FakeStorage Storage) Create(bool withStorage = false)
    {
        var factory = new FakeSessionFactory();
        var storage = new FakeStorage();
        if (withStorage)
        {
            storage.Profiles.Add(Profile);
        }

        var vm = new TerminalViewModel(Profile, factory, new FakeDialogs(), withStorage ? storage : null);
        RunDispatcher();
        factory.Sessions[0].Emit(Encoding.UTF8.GetBytes("alpha\r\nbeta alpha\r\ngamma"));
        RunDispatcher();
        return (vm, factory, storage);
    }

    /// <summary>Toggle opens the bar; typing searches; status shows the count.</summary>
    [AvaloniaFact]
    public async Task Search_ToggleAndType_ReportsCount()
    {
        var (vm, _, _) = Create();
        Assert.False(vm.IsSearchVisible);

        vm.ToggleSearchCommand.Execute(null);
        Assert.True(vm.IsSearchVisible);

        vm.SearchText = "alpha";
        Assert.Equal("2 matches", vm.SearchStatus);

        vm.SearchNextCommand.Execute(null);
        Assert.Equal("1 of 2", vm.SearchStatus);
        vm.SearchNextCommand.Execute(null);
        Assert.Equal("2 of 2", vm.SearchStatus);
        vm.SearchNextCommand.Execute(null);
        Assert.Equal("1 of 2", vm.SearchStatus); // wrap
        vm.SearchPreviousCommand.Execute(null);
        Assert.Equal("2 of 2", vm.SearchStatus); // wrap back

        await vm.DisposeAsync();
    }

    /// <summary>No-match term reports "No matches"; next/prev are safe.</summary>
    [AvaloniaFact]
    public async Task Search_NoMatches_StatusAndSafeSteps()
    {
        var (vm, _, _) = Create();
        vm.ToggleSearchCommand.Execute(null);
        vm.SearchText = "absent";
        Assert.Equal("No matches", vm.SearchStatus);

        vm.SearchNextCommand.Execute(null);
        vm.SearchPreviousCommand.Execute(null);
        Assert.Equal("No matches", vm.SearchStatus);

        await vm.DisposeAsync();
    }

    /// <summary>Esc/close hides the bar and clears highlights + status.</summary>
    [AvaloniaFact]
    public async Task Search_Close_ClearsState()
    {
        var (vm, _, _) = Create();
        vm.ToggleSearchCommand.Execute(null);
        vm.SearchText = "alpha";

        vm.CloseSearchCommand.Execute(null);
        Assert.False(vm.IsSearchVisible);
        Assert.Null(vm.SearchStatus);
        lock (vm.Bridge.AcquireLock())
        {
            Assert.Empty(vm.Bridge.GetSearchHighlights());
        }

        await vm.DisposeAsync();
    }

    /// <summary>Live output between steps: stale results re-search transparently.</summary>
    [AvaloniaFact]
    public async Task Search_StaleAfterOutput_ResearchedOnStep()
    {
        var (vm, factory, _) = Create();
        vm.ToggleSearchCommand.Execute(null);
        vm.SearchText = "alpha";
        vm.SearchNextCommand.Execute(null);
        Assert.Equal("1 of 2", vm.SearchStatus);

        // New output invalidates the snapshot; stepping re-runs the search.
        // Emit feeds on a thread-pool continuation (async void event path) —
        // yield so it can run, then wait until the text lands in the buffer.
        factory.Sessions[0].Emit(Encoding.UTF8.GetBytes("\r\nalpha again"));
        await Task.Yield();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var landed = false;
        while (sw.ElapsedMilliseconds < 2000 && !landed)
        {
            lock (vm.Bridge.AcquireLock())
            {
                var buffer = vm.Bridge.Terminal.Buffer;
                var total = buffer.ScrollbackCount + buffer.Rows;
                for (var i = 0; i < total; i++)
                {
                    if (buffer.TranslateLineToString(i, true).Contains("again", StringComparison.Ordinal))
                    {
                        landed = true;
                        break;
                    }
                }
            }

            if (!landed)
            {
                await Task.Delay(10);
            }
        }

        Assert.True(landed, "new output never reached the buffer");

        RunDispatcher();
        vm.SearchNextCommand.Execute(null);
        Assert.Equal("2 of 3", vm.SearchStatus);

        await vm.DisposeAsync();
    }

    /// <summary>Zoom in/out steps one point, clamped to 6–72; display text follows.</summary>
    [AvaloniaFact]
    public async Task Zoom_StepsAndClamps()
    {
        var (vm, _, _) = Create();
        Assert.Equal(14.0, vm.ZoomFontSize);
        Assert.Equal("14 pt", vm.FontSizeDisplay);

        vm.ZoomInCommand.Execute(null);
        Assert.Equal(15.0, vm.ZoomFontSize);
        vm.ZoomOutCommand.Execute(null);
        Assert.Equal(14.0, vm.ZoomFontSize);

        for (var i = 0; i < 100; i++) vm.ZoomOutCommand.Execute(null);
        Assert.Equal(TerminalViewModel.MinFontSize, vm.ZoomFontSize);
        for (var i = 0; i < 200; i++) vm.ZoomInCommand.Execute(null);
        Assert.Equal(TerminalViewModel.MaxFontSize, vm.ZoomFontSize);

        vm.ZoomResetCommand.Execute(null);
        Assert.Equal(14.0, vm.ZoomFontSize);

        await vm.DisposeAsync();
    }

    /// <summary>Zoom persists FontSize into the saved profile (upsert by Id).</summary>
    [AvaloniaFact]
    public async Task Zoom_PersistsToSavedProfile()
    {
        var (vm, _, storage) = Create(withStorage: true);
        vm.ZoomInCommand.Execute(null);
        vm.ZoomInCommand.Execute(null);
        await Task.Yield(); // fire-and-forget persistence
        RunDispatcher();

        Assert.Equal(16.0, Assert.Single(storage.Profiles).FontSize);

        await vm.DisposeAsync();
    }

    /// <summary>Ad-hoc session (no storage entry): zoom works, nothing persisted.</summary>
    [AvaloniaFact]
    public async Task Zoom_AdHocSession_NoPersistence()
    {
        var (vm, _, storage) = Create(withStorage: true);
        storage.Profiles.Clear(); // profile no longer saved
        vm.ZoomInCommand.Execute(null);
        await Task.Yield();
        RunDispatcher();

        Assert.Equal(15.0, vm.ZoomFontSize);
        Assert.Empty(storage.Profiles);

        await vm.DisposeAsync();
    }
}