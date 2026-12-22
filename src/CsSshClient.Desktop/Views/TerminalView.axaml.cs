using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using CsSshClient.Desktop.Services;
using CsSshClient.Desktop.ViewModels;
using XtermSharp.Net.Avalonia.Controls;

namespace CsSshClient.Desktop.Views;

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
            oldVm.PropertyChanged -= OnVmPropertyChanged;
            _subscribedVm = null;
        }

        if (DataContext is TerminalViewModel vm)
        {
            vm.BridgeChanged += OnBridgeChanged;
            vm.PropertyChanged += OnVmPropertyChanged;
            _subscribedVm = vm;
        }

        RebuildControl();
    }

    private TerminalViewModel? _subscribedVm;

    /// <summary>Reconnect swapped the bridge: rebuild the control against it.</summary>
    private void OnBridgeChanged() => RebuildControl();

    /// <summary>
    /// 0.1.6: VM → view reactions: zoom size applies to the control (metrics
    /// rebuild + SIGWINCH stay in the control/bridge); search-bar visibility
    /// moves focus between the entry box and the terminal.
    /// </summary>
    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (DataContext is not TerminalViewModel vm)
        {
            return;
        }

        if (e.PropertyName == nameof(TerminalViewModel.ZoomFontSize) && _control is { } control)
        {
            control.FontSize = TerminalViewModel.PointsToDips(vm.ZoomFontSize);
        }
        else if (e.PropertyName == nameof(TerminalViewModel.FontFamily) && _control is { } fontControl)
        {
            fontControl.FontFamily = TerminalFontService.ToTerminalFontFamily(vm.FontFamily);
        }
        else if (e.PropertyName == nameof(TerminalViewModel.IsSearchVisible))
        {
            if (vm.IsSearchVisible)
            {
                // Focus the entry after layout so the user can type immediately.
                Dispatcher.UIThread.Post(() => this.FindControl<TextBox>("SearchBox")?.Focus(), DispatcherPriority.Input);
            }
            else
            {
                _control?.Focus(); // Esc/close returns typing to the session
            }
        }
    }

    /// <summary>
    /// Search-box keys (0.1.6): Enter next, Shift+Enter previous, Esc closes.
    /// Everything else stays with the TextBox (no terminal forwarding).
    /// </summary>
    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not TerminalViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                vm.SearchPreviousCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Enter:
                vm.SearchNextCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Escape:
                vm.CloseSearchCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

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
            _control = new TerminalControl(vm.Bridge)
            {
                FontSize = TerminalViewModel.PointsToDips(vm.ZoomFontSize),
                FontFamily = TerminalFontService.ToTerminalFontFamily(vm.FontFamily)
            };
            // 0.1.6: control raises intent, VM owns state (MVVM seam).
            _control.SearchRequested += () => vm.ToggleSearchCommand.Execute(null);
            _control.ZoomRequested += delta =>
            {
                switch (delta)
                {
                    case > 0: vm.ZoomInCommand.Execute(null); break;
                    case < 0: vm.ZoomOutCommand.Execute(null); break;
                    default: vm.ZoomResetCommand.Execute(null); break;
                }
            };
            host.Children.Add(_control);

            // 0.1.7: OSC 52 clipboard seams — engine events fire on the SSH/parser
            // thread; clipboard APIs are UI-thread-only, so post to the dispatcher.
            // No VM state: clipboard I/O is a view concern (like Copy/Paste menu).
            var bridge = vm.Bridge;
            bridge.ClipboardWriteRequested += text =>
                Dispatcher.UIThread.Post(() => _ = Osc52WriteAsync(text));
            bridge.ClipboardQueryRequested += selection =>
                Dispatcher.UIThread.Post(() => _ = Osc52QueryAsync(bridge, selection));

            // Focus so keystrokes reach the terminal immediately (docs/prompt/0.1.0/04 §3).
            _control.AttachedToVisualTree += (_, _) => _control.Focus();
        }
    }

    /// <summary>
    /// OSC 52 write (gate already passed in the engine): put the remote-supplied
    /// text on the system clipboard. UI thread only.
    /// </summary>
    private async Task Osc52WriteAsync(string text)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return; // no clipboard surface (detached view): drop silently
        }

        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(text));
        // Ownership passes to the clipboard; do not dispose (API contract).
        await clipboard.SetDataAsync(transfer);
    }

    /// <summary>
    /// OSC 52 query (gate already passed): read the clipboard and answer the
    /// remote via the bridge. Empty/unavailable clipboard → empty payload so
    /// waiting apps don't hang. UI thread only.
    /// </summary>
    private async Task Osc52QueryAsync(XtermSharp.Net.Avalonia.Bridge.TerminalBridge bridge, string selection)
    {
        string? text = null;
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            using var transfer = await clipboard.TryGetDataAsync();
            // Returned transfer must be disposed by the caller (API contract).
            text = transfer is null ? null : await transfer.TryGetTextAsync();
        }

        bridge.SendClipboardQueryResponse(selection, text);
    }
}