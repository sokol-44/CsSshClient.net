using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using LightSshClient.Desktop.ViewModels;

namespace LightSshClient.Desktop.Views;

/// <summary>
/// Root window (docs/prompt/0.1.0/04 §3): flat tab strip + templated tab content.
/// DataContext is the DI-resolved MainWindowViewModel (set in App).
/// Also owns the single diagnostics window instance (0.1.2).
/// </summary>
public partial class MainWindow : Window
{
    private DiagnosticsWindow? _diagnostics;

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
            }
        };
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

        _diagnostics = new DiagnosticsWindow(new DiagnosticsViewModel());
        _diagnostics.Show(this);
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}