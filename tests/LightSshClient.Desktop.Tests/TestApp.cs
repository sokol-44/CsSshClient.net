using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

// Wires every test in this assembly to the headless Avalonia application below.
// Required once per test assembly by Avalonia.Headless.XUnit.
[assembly: AvaloniaTestApplication(typeof(LightSshClient.Desktop.Tests.TestAppBuilder))]

namespace LightSshClient.Desktop.Tests;

/// <summary>
/// Minimal headless application for ViewModel tests. ViewModels post to
/// Dispatcher.UIThread, so tests run under [AvaloniaFact] on a real dispatcher.
/// </summary>
public sealed class TestApp : Application
{
    /// <summary>Applies the Fluent theme (mandatory even headlessly).</summary>
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }
}

/// <summary>
/// Entry point referenced by <c>[AvaloniaTestApplication]</c>; the headless
/// session calls <see cref="BuildAvaloniaApp"/> to construct the application.
/// </summary>
public static class TestAppBuilder
{
    /// <summary>Builds the app with the headless platform (no real windowing).</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
