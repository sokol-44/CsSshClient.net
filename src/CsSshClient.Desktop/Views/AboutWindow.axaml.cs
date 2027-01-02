using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CsSshClient.Core.Services;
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

    /// <summary>Returns true for absolute http/https URIs allowed to be launched externally (0.2.17 T5).</summary>
    internal static bool TryGetAllowedExternalUri(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed)) return false;
        if (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp) return false;
        uri = parsed;
        return true;
    }

    /// <summary>Opens a link row in the system browser.</summary>
    internal void OnLink(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AboutField { IsLink: true, Value: { } url } }
            && TryGetAllowedExternalUri(url, out var uri)
            && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
        {
            _ = LaunchUriSafelyAsync(launcher, uri!);
        }
    }

    /// <summary>Opens selected component URL in the system browser.</summary>
    internal void OnComponentLink(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel { SelectedComponent.Url: { } url }
            && TryGetAllowedExternalUri(url, out var uri)
            && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
        {
            _ = LaunchUriSafelyAsync(launcher, uri!);
        }
    }

    /// <summary>Launches an allowed URI and logs failures instead of crashing the process.</summary>
    internal static async Task LaunchUriSafelyAsync(Avalonia.Platform.Storage.ILauncher launcher, Uri uri)
    {
        try
        {
            await launcher.LaunchUriAsync(uri);
        }
        catch (Exception ex)
        {
            DebugLog.Emit(DiagnosticLevel.Basic, $"external link launch failed ({ex.GetType().Name}): {ex.Message}");
        }
    }

    /// <summary>XAML loader hook (source-generated partial).</summary>
    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
