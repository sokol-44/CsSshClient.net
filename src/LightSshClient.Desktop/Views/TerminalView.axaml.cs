using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using LightSshClient.Desktop.ViewModels;
using LightSshClient.Terminal.Controls;

namespace LightSshClient.Desktop.Views;

/// <summary>
/// Active-session view (docs/04 §3): hosts TerminalControl (created in code-behind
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

    /// <summary>
    /// Builds the TerminalControl when the VM arrives (DataTemplate reuse means
    /// DataContext can change; rebuild to rebind the new bridge).
    /// </summary>
    private void OnDataContextChanged(object? sender, EventArgs e)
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

            // Focus so keystrokes reach the terminal immediately (docs/04 §3).
            _control.AttachedToVisualTree += (_, _) => _control.Focus();
        }
    }
}