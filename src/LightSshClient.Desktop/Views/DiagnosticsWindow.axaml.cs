using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using LightSshClient.Desktop.ViewModels;

namespace LightSshClient.Desktop.Views;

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

        // Window close detaches the hub sink (no leak across open/close cycles).
        Closed += (_, _) => _vm?.Dispose();
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
