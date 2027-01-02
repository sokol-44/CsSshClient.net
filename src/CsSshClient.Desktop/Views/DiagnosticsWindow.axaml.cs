using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.ViewModels;
using System;
using System.Threading.Tasks;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// Read-only diagnostics window (docs/project-prompts/0.1.2-debug.md §3): shows the DebugLog
/// hub's lines via <see cref="DiagnosticsViewModel"/>. Closing the window
/// disposes the VM (detaches the sink) but does NOT change the verbosity
/// level — stderr logging continues if enabled.
/// </summary>
public partial class DiagnosticsWindow : Window
{
    private DiagnosticsViewModel? _vm;

    /// <summary>Severity tinting for log lines (0.2.28).</summary>
    public static readonly IValueConverter SeverityBrushConverter =
        new FuncValueConverter<string, IBrush>(line =>
        {
            if (line is null)
            {
                return Brushes.Transparent;
            }

            if (line.Contains(": [error]", StringComparison.OrdinalIgnoreCase) || line.Contains(" error", StringComparison.OrdinalIgnoreCase))
            {
                return new SolidColorBrush(Color.Parse("#18F48771"));
            }

            if (line.Contains(": [warn]", StringComparison.OrdinalIgnoreCase) || line.Contains(" warn", StringComparison.OrdinalIgnoreCase))
            {
                return new SolidColorBrush(Color.Parse("#18CCA700"));
            }

            return Brushes.Transparent;
        });

    /// <summary>Design-time / XAML constructor.</summary>
    public DiagnosticsWindow()
    {
        InitializeComponent();
    }

    /// <summary>Creates the window with its VM and auto-scroll wiring.</summary>
    /// <param name="vm">Diagnostics VM (owned by this window; disposed on close).</param>
    public DiagnosticsWindow(DiagnosticsViewModel vm) : this()
    {
        _vm = vm;
        DataContext = vm;

        var list = this.FindControl<ListBox>("LogList")!;
        // Auto-scroll: after each batched flush the collection changes; post the
        // scroll so layout has measured the new items first.
        vm.FilteredLines.CollectionChanged += (_, _) =>
        {
            if (vm.AutoScroll && vm.FilteredLines.Count > 0)
            {
                Dispatcher.UIThread.Post(() => list.ScrollIntoView(vm.FilteredLines[^1]), DispatcherPriority.Background);
            }
        };

        var export = this.FindControl<Button>("ExportBundleButton");
        if (export is not null)
        {
            export.Click += OnExportBundleClick;
        }

        // Window close detaches the hub sink (no leak across open/close cycles).
        Closed += (_, _) => _vm?.Dispose();
    }

    /// <summary>
    /// Handles the Export Bundle button click.
    /// </summary>
    /// <param name="sender">Event sender.</param>
    /// <param name="e">Routed event arguments.</param>
    private void OnExportBundleClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => _ = ExportBundleSafelyAsync();

    private async Task ExportBundleSafelyAsync()
    {
        try
        {
            await ExportBundleAsync();
        }
        catch (Exception ex)
        {
            if (_vm is not null) _vm.StatusText = "Export failed: " + ex.Message;
        }
    }

    /// <summary>
    /// Exports a diagnostics bundle after prompting for options and destination.
    /// </summary>
    /// <returns>A task that completes when export finishes.</returns>
    private async Task ExportBundleAsync()
    {
        if (_vm is null) return;
        var diag = DiagnosticsConfigLoader.Load();
        var suggested = $"cssshclient-diagnostics-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip";
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export Diagnostic Bundle",
            SuggestedFileName = suggested,
            SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(diag.DumpDirectory),
            FileTypeChoices = new[] { new FilePickerFileType("Zip") { Patterns = new[] { "*.zip" } } }
        });
        var path = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        // Native dumps opt-in with explicit warning (default No).
        var includeNative = await ConfirmIncludeNativeDumpsAsync(diag.Config.ExportDefaultIncludeNativeDumps);
        if (includeNative is null)
        {
            _vm.StatusText = "Export cancelled.";
            return;
        }

        await _vm.ExportBundleAsync(path, includeNative.Value);
    }

    /// <summary>
    /// Prompts the user to confirm whether native dumps should be included.
    /// </summary>
    /// <param name="defaultIncludeNativeDumps">Default choice.</param>
    /// <returns><c>true</c> to include native dumps; <c>false</c> to exclude; <c>null</c> if canceled.</returns>
    private async Task<bool?> ConfirmIncludeNativeDumpsAsync(bool defaultIncludeNativeDumps)
    {
        var tcs = new TaskCompletionSource<bool?>();
        var noBtn = new Button { Name = "NoBtn", Content = "No (recommended)", MinWidth = 140, IsDefault = !defaultIncludeNativeDumps };
        var yesBtn = new Button { Name = "YesBtn", Content = "Include native dumps", MinWidth = 140, IsDefault = defaultIncludeNativeDumps };
        var cancelBtn = new Button { Name = "CancelBtn", Content = "Cancel", MinWidth = 80, IsCancel = true };
        var confirm = new Window
        {
            Title = "Include native dumps?",
            Width = 580,
            Height = 210,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Include native memory dumps (.dmp/core) if present? Native dumps may contain secrets from process memory. Default is No.",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    },
                    new StackPanel
                    {
                        Orientation = Avalonia.Layout.Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                        Children = { cancelBtn, noBtn, yesBtn }
                    }
                }
            }
        };
        noBtn.Click += (_, _) => { tcs.TrySetResult(false); confirm.Close(); };
        yesBtn.Click += (_, _) => { tcs.TrySetResult(true); confirm.Close(); };
        cancelBtn.Click += (_, _) => { tcs.TrySetResult(null); confirm.Close(); };
        confirm.Closed += (_, _) => tcs.TrySetResult(null);
        await confirm.ShowDialog(this);
        return await tcs.Task;
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
