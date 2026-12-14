using Avalonia.Controls;
using Avalonia.Markup.Xaml;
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
        vm.Lines.CollectionChanged += (_, _) =>
        {
            if (vm.AutoScroll && vm.Lines.Count > 0)
            {
                Dispatcher.UIThread.Post(() => list.ScrollIntoView(vm.Lines[^1]), DispatcherPriority.Background);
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

    private async void OnExportBundleClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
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
        var includeNative = false;
        if (diag.Config.ExportDefaultIncludeNativeDumps)
        {
            // still confirm; default only preselects in future UI
        }
        var confirm = new Window
        {
            Title = "Include native dumps?",
            Width = 560,
            Height = 190,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Avalonia.Thickness(16),
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = "Include native memory dumps (.dmp/core) if present? Native dumps may contain secrets from process memory. Default is No.", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation = Avalonia.Layout.Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            new Button { Name = "NoBtn", Content = "No (recommended)", IsDefault = true },
                            new Button { Name = "YesBtn", Content = "Include native dumps" }
                        }
                    }
                }
            }
        };
        var tcs = new TaskCompletionSource<bool>();
        confirm.Opened += (_, _) =>
        {
            var panel = (StackPanel)((StackPanel)confirm.Content!).Children[1];
            ((Button)panel.Children[0]).Click += (_, _) => { tcs.TrySetResult(false); confirm.Close(); };
            ((Button)panel.Children[1]).Click += (_, _) => { tcs.TrySetResult(true); confirm.Close(); };
        };
        confirm.Closed += (_, _) => tcs.TrySetResult(false);
        await confirm.ShowDialog(this);
        includeNative = await tcs.Task;

        await _vm.ExportBundleAsync(path, includeNative);
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
