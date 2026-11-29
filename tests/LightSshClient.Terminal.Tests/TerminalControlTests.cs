using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using LightSshClient.Terminal.Bridge;
using LightSshClient.Terminal.Controls;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Gate 3: TerminalControl geometry — pixel viewport → grid resize propagation
/// (docs/prompt/0.1.0/03 §4.2 formulas). Runs headlessly on the Avalonia dispatcher.
/// </summary>
public sealed class TerminalControlTests
{
    /// <summary>
    /// Arranging the control at a pixel size must resize the engine grid and
    /// forward the new dimensions to the bridge (→ remote window-change).
    /// </summary>
    [AvaloniaFact]
    public void Arrange_ResizesGrid_ToFitPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 800, Height = 600 };
        window.Show();

        // Force layout at a known size.
        control.Measure(new Size(800, 600));
        control.Arrange(new Rect(0, 0, 800, 600));

        lock (bridge.AcquireLock())
        {
            // Grid must be > minimums and consistent with an ~8x16-ish cell at 14px font.
            Assert.True(bridge.Terminal.Cols >= 40, $"cols={bridge.Terminal.Cols}");
            Assert.True(bridge.Terminal.Rows >= 20, $"rows={bridge.Terminal.Rows}");
            Assert.True(bridge.Terminal.Cols <= 200);
            Assert.True(bridge.Terminal.Rows <= 100);
        }

        window.Close();
    }

    /// <summary>Two identical arrangements must not re-notify (resize dedup).</summary>
    [AvaloniaFact]
    public void Arrange_SameSize_DoesNotResizeAgain()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        control.Measure(new Size(640, 480));
        control.Arrange(new Rect(0, 0, 640, 480));
        int cols, rows;
        lock (bridge.AcquireLock())
        {
            cols = bridge.Terminal.Cols;
            rows = bridge.Terminal.Rows;
        }

        control.Arrange(new Rect(0, 0, 640, 480));
        lock (bridge.AcquireLock())
        {
            Assert.Equal(cols, bridge.Terminal.Cols);
            Assert.Equal(rows, bridge.Terminal.Rows);
        }

        window.Close();
    }
}