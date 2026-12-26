using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// Root window (docs/prompt/0.1.0/04 §3): flat tab strip + templated tab content.
/// DataContext is the DI-resolved MainWindowViewModel (set in App).
/// Also owns the single diagnostics window instance (0.1.2).
/// </summary>
public partial class MainWindow : Window
{
    private DiagnosticsWindow? _diagnostics;
    private AboutWindow? _about;
    private Border? _tabStrip;

    /// <summary>Loads the XAML layout and wires the diagnostics-window request.</summary>
    public MainWindow()
    {
        InitializeComponent();

        // The VM raises an event; the View creates the window (MVVM boundary).
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.DiagnosticsRequested += ShowDiagnostics;
                vm.AboutRequested += ShowAbout;
                // 0.1.36: --no-tabs hides the strip. Applied here (not in XAML) so
                // the mode switch needs no binding on the shared tab-strip markup.
                vm.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(MainWindowViewModel.ShowTabs))
                    {
                        ApplyTabStripVisibility(vm);
                    }
                };
                ApplyTabStripVisibility(vm);
            }
        };
    }

    /// <summary>Shows (or re-focuses) the single Information/About window.</summary>
    private void ShowAbout()
    {
        // Same singleton pattern as diagnostics: re-opening focuses the existing
        // window instead of stacking duplicates.
        if (_about is { IsVisible: true })
        {
            _about.Activate();
            return;
        }
        _about = new AboutWindow(new AboutViewModel());
        _about.Show(this);
    }

    /// <summary>Shows or hides the tab strip according to the CLI mode switch.</summary>
    private void ApplyTabStripVisibility(MainWindowViewModel vm)
    {
        // 0.2.28: named lookup replaces the fragile positional first-Border query.
        _tabStrip ??= this.FindControl<Border>("TabStripBorder");
        if (_tabStrip is not null)
        {
            _tabStrip.IsVisible = vm.ShowTabs;
        }
    }

    /// <summary>Applies the selected theme preference from the Settings gear (0.2.28).</summary>
    private void OnThemeMenuClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string tag })
        {
            return;
        }

        var preference = tag switch
        {
            "Light" => AppThemePreference.Light,
            "Dark" => AppThemePreference.Dark,
            _ => AppThemePreference.System
        };
        App.ApplyTheme(preference);
    }

    /// <summary>Shows (or re-focuses) the single diagnostics window.</summary>
    private void ShowDiagnostics()
    {
        // Singleton per main window: re-opening focuses instead of stacking
        // duplicate sinks/windows.
        if (_diagnostics is { IsVisible: true })
        {
            _diagnostics.Activate();
            return;
        }

        // Snapshot the selected tab at open time: the connection tab shows
        // configured values only and is hidden when no terminal is selected.
        _diagnostics = new DiagnosticsWindow(new DiagnosticsViewModel(DataContext as MainWindowViewModel is { } vm ? vm.SelectedTab : null));
        _diagnostics.Show(this);
    }

    /// <summary>Records that the user requested window close (for hang-dump forensics).</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        RuntimeStage.Set("window.closing");
        DebugLog.Emit(DiagnosticLevel.Basic, "window close requested");
        base.OnClosing(e);
    }

    /// <summary>
    /// Diagnostic watchdog: if app shutdown hangs after close (e.g. SSH dispose deadlock),
    /// force a dump after configured watchdog timeout so the process leaves forensic evidence.
    /// Uses 0.2.6 diagnostics config (watchdogTimeoutSeconds; 0 disables).
    /// </summary>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        RuntimeStage.Set("window.closed");
        var timeoutSeconds = DumpAndExitService.ConfiguredWatchdogTimeoutSeconds;
        if (timeoutSeconds <= 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(timeoutSeconds)).ConfigureAwait(false);
                RuntimeStage.Set("close.watchdog.timeout");
                DebugLog.Emit(DiagnosticLevel.Basic, $"close watchdog: process still alive {timeoutSeconds}s after window close; forcing dump");
                DumpAndExitService.LastExitCode = DumpAndExitService.WatchdogExitCode;
                DumpAndExitService.TriggerAndWriteNow("close-watchdog", RuntimeStage.Current);
                Environment.Exit(DumpAndExitService.WatchdogExitCode);
            }
            catch (Exception ex)
            {
                DebugLog.Emit(DiagnosticLevel.Basic, $"close watchdog failed ({ex.GetType().Name})");
            }
        });
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
