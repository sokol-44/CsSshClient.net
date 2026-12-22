using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CsSshClient.Desktop.ViewModels;

namespace CsSshClient.Desktop.Views;

/// <summary>
/// 0.1.36/0.2.16: Information/About window. Top: generic app info. Bottom: component details/links.
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>Design-time constructor.</summary>
    public AboutWindow() => InitializeComponent();

    /// <summary>Creates the window with its pre-built field list.</summary>
    /// <param name="vm">About state (owned by this window's DataContext).</param>
    public AboutWindow(AboutViewModel vm) : this() => DataContext = vm;

    /// <summary>Closes the window.</summary>
    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    /// <summary>Opens a link row in the system browser.</summary>
    private async void OnLink(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AboutField { IsLink: true, Value: { } url } }
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
        {
            await launcher.LaunchUriAsync(uri);
        }
    }

    /// <summary>Opens selected component URL in the system browser.</summary>
    private async void OnComponentLink(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel { SelectedComponent.Url: { } url }
            && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
        {
            await launcher.LaunchUriAsync(uri);
        }
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
