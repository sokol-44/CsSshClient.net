using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Smoke tests proving the headless Avalonia platform is wired correctly.
/// [AvaloniaFact] (instead of [Fact]) runs the test on the Avalonia dispatcher
/// thread, which real controls require.
/// </summary>
public class HeadlessPlatformTests
{
    /// <summary>
    /// Verifies a real Window can be shown and its content accessed headlessly —
    /// the prerequisite for later TerminalControl rendering tests.
    /// </summary>
    [AvaloniaFact]
    public void Window_Can_Be_Shown_Headlessly()
    {
        var textBlock = new TextBlock { Text = "headless" };
        var window = new Window { Content = textBlock };

        window.Show();

        Assert.Equal("headless", textBlock.Text);
        window.Close();
    }
}
