using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using LightSshClient.Desktop.ViewModels;
using LightSshClient.Terminal.Controls;

namespace LightSshClient.Desktop.Views;

/// <summary>
/// Active-session view (docs/prompt/0.1.0/04 §3): hosts TerminalControl (created in code-behind
/// because its constructor needs the bridge instance), focuses it on attach,
/// and shows the disconnected banner from the VM.
/// </summary>
public partial class TerminalView : UserControl
{
    private TerminalControl? _control;

    /// <summary>Green/grey status dot converter for the status bar.</summary>
    public static readonly IValueConverter StatusBrushConverter =
        new FuncValueConverter<bool, IBrush>(connected =>
            connected ? new SolidColorBrush(Color.Parse("#4EC94E")) : new SolidColorBrush(Color.Parse("#6E6E6E")));

    /// <summary>Loads the XAML layout.</summary>
    public TerminalView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    /// <summary>XAML loader hook.</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    /// <summary>Copies the current selection to the system clipboard (context menu).</summary>
    private void OnMenuCopy(object? sender, RoutedEventArgs e) => _ = CopySelectionAsync();

    /// <summary>Pastes clipboard text into the session (context menu).</summary>
    private void OnMenuPaste(object? sender, RoutedEventArgs e) => _ = PasteAsync();

    /// <summary>Drops scrollback history, keeping the visible screen (context menu).</summary>
    private void OnMenuClearScrollback(object? sender, RoutedEventArgs e) => ClearScrollback();

    /// <summary>Copies the current selection to the system clipboard (context menu).</summary>
    public Task CopySelectionAsync() => _control?.CopySelectionAsync() ?? Task.CompletedTask;

    /// <summary>Pastes clipboard text into the session (context menu).</summary>
    public Task PasteAsync() => _control?.PasteAsync() ?? Task.CompletedTask;

    /// <summary>Drops scrollback history, keeping the visible screen (context menu).</summary>
    public void ClearScrollback()
    {
        if (DataContext is TerminalViewModel vm)
        {
            vm.Bridge.ClearScrollback();
        }
    }

    /// <summary>
    /// Builds the TerminalControl when the VM arrives (DataTemplate reuse means
    /// DataContext can change; rebuild to rebind the new bridge). Also rebuilds
    /// on BridgeChanged (Reconnect installs a fresh bridge on the same VM).
    /// </summary>
    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is { } oldVm)
        {
            oldVm.BridgeChanged -= OnBridgeChanged;
            _subscribedVm = null;
        }

        if (DataContext is TerminalViewModel vm)
        {
            vm.BridgeChanged += OnBridgeChanged;
            _subscribedVm = vm;
        }

        RebuildControl();
    }

    private TerminalViewModel? _subscribedVm;

    /// <summary>Reconnect swapped the bridge: rebuild the control against it.</summary>
    private void OnBridgeChanged() => RebuildControl();

    /// <summary>Creates the TerminalControl for the current VM's bridge.</summary>
    private void RebuildControl()
    {
        var host = this.FindControl<Panel>("TerminalHost");
        if (host is null)
        {
            return;
        }

        host.Children.Clear();
        _control = null;

        if (DataContext is TerminalViewModel vm)
        {
            _control = new TerminalControl(vm.Bridge) { FontSize = vm.Profile.FontSize };
            host.Children.Add(_control);

            // Focus so keystrokes reach the terminal immediately (docs/prompt/0.1.0/04 §3).
            _control.AttachedToVisualTree += (_, _) => _control.Focus();
        }
    }
}