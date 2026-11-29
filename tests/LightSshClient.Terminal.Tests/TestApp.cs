using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

// Wires every test in this assembly to the headless Avalonia application below.
// Required once per test assembly by Avalonia.Headless.XUnit.
[assembly: AvaloniaTestApplication(typeof(LightSshClient.Terminal.Tests.TestAppBuilder))]

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Minimal headless application for UI tests. A theme is mandatory even
/// headlessly — controls need style-provided templates to measure/render.
/// Styles are added in code (no XAML) to keep the test project build simple.
/// </summary>
public sealed class TestApp : Application
{
    /// <summary>Applies the Fluent theme required by headless controls.</summary>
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
    /// <summary>
    /// Builds the app with the headless platform (no real windowing).
    /// UseSkia + UseHeadlessDrawing=false enable real Skia rendering so
    /// CaptureRenderedFrame works (0.1.7 ColorRenderTests pixel asserts).
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions
        {
            UseHeadlessDrawing = false
        });
}
