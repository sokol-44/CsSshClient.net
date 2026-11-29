using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace LightSshClient.Desktop.Views;

/// <summary>
/// Root window (docs/prompt/0.1.0/04 §3): flat tab strip + templated tab content.
/// DataContext is the DI-resolved MainWindowViewModel (set in App).
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Loads the XAML layout.</summary>
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}