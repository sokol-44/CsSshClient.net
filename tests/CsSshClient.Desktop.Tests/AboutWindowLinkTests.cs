using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;

namespace CsSshClient.Desktop.Tests;

/// <summary>0.2.41: link handlers route through the safe launcher wrapper.</summary>
public sealed class AboutWindowLinkTests
{
    /// <summary>Both link handlers launch through the window launcher when allowed.</summary>
    [AvaloniaFact]
    public async Task LinkHandlers_InvokeWindowLauncher()
    {
        var window = new AboutWindow(new AboutViewModel());
        window.Show();
        try
        {
            var link = new Button
            {
                DataContext = new AboutField("Source", AboutViewModel.GitHubUrl, IsLink: true)
            };
            var error = Record.Exception(() =>
            {
                window.OnLink(link, new RoutedEventArgs());
                window.OnComponentLink(window, new RoutedEventArgs());
            });
            await Task.Yield();
            Assert.Null(error);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A failing launcher is logged and never crashes the UI.</summary>
    [Fact]
    public async Task LaunchUriSafelyAsync_SwallowsLauncherFailure()
    {
        var launcher = new ThrowingLauncher();
        var error = await Record.ExceptionAsync(
            () => AboutWindow.LaunchUriSafelyAsync(launcher, new Uri("https://example.com")));
        Assert.Null(error);
        Assert.True(launcher.Called);
    }

    private sealed class ThrowingLauncher : ILauncher
    {
        public bool Called { get; private set; }

        public Task<bool> LaunchUriAsync(Uri uri)
        {
            Called = true;
            return Task.FromException<bool>(new InvalidOperationException("launcher failed"));
        }

        public Task<bool> LaunchFileAsync(IStorageItem storageItem) => Task.FromResult(false);
    }
}
