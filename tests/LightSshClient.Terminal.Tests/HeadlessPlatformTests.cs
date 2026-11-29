using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;

namespace LightSshClient.Terminal.Tests;

public class HeadlessPlatformTests
{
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
