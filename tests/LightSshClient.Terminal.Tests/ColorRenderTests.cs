using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using LightSshClient.Terminal.Bridge;
using LightSshClient.Terminal.Controls;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.7 T4: renderer ColorContext — OSC 11 background override must reach
/// actual pixels (canvas.Clear uses the effective background, not the theme
/// constant), and OSC 111 reset must restore the theme. Headless frame capture.
/// </summary>
public sealed class ColorRenderTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Captures one headless frame of the window's client area.</summary>
    private static SkiaSharp.SKBitmap Capture(Window window)
    {
        // Force a render pass before capture (CaptureRenderedFrame returns null
        // when no frame has been drawn yet — the 16 ms timer hasn't fired).
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.InvalidateVisual();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new System.IO.MemoryStream();
        frame!.Save(stream, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        stream.Position = 0;
        return SkiaSharp.SKBitmap.Decode(stream);
    }

    /// <summary>
    /// Captures frames until the bottom-right background pixel satisfies the
    /// predicate (bounded retry). The headless compositor can hand back the
    /// PREVIOUS frame right after InvalidateVisual — Release full-suite runs
    /// surfaced the stale frame (red after OSC 111 reset). Polling with real
    /// dispatcher turns makes the assertion frame-accurate instead of racy.
    /// </summary>
    private static SkiaSharp.SKBitmap CaptureUntil(Window window, Func<SkiaSharp.SKColor, bool> backgroundOk)
    {
        SkiaSharp.SKBitmap? last = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            last?.Dispose();
            last = Capture(window);
            var px = last.GetPixel(last.Width - 2, last.Height - 2);
            if (backgroundOk(px))
            {
                return last;
            }
            // Yield to the dispatcher/compositor so a NEW frame is produced.
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            System.Threading.Thread.Sleep(20);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
        Assert.NotNull(last);
        var final = last!.GetPixel(last.Width - 2, last.Height - 2);
        Assert.Fail($"background pixel never converged, last={final}");
        return last; // unreachable
    }

    /// <summary>OSC 11 override paints the canvas background; OSC 111 restores the theme.</summary>
    [AvaloniaFact]
    public void Osc11_BackgroundOverride_ReachesPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 320, Height = 240 };
        window.Show();
        control.Measure(new Size(320, 240));
        control.Arrange(new Rect(0, 0, 320, 240));

        // Override to pure red, then force a repaint.
        Feed(bridge, "\x1b]11;#ff0000\x07");
        bridge.MarkDirty();
        using (var overridden = CaptureUntil(window, px => px.Red > 200 && px.Green < 60 && px.Blue < 60))
        {
            // Bottom-right corner: no glyphs, no cursor — pure canvas background.
            var px = overridden.GetPixel(overridden.Width - 2, overridden.Height - 2);
            Assert.True(px.Red > 200 && px.Green < 60 && px.Blue < 60,
                $"expected red override background, got {px}");
        }

        // Reset: theme background (#1E1E1E) must return.
        Feed(bridge, "\x1b]111\x07");
        bridge.MarkDirty();
        using (var restored = CaptureUntil(window, px => px.Red < 60 && px.Green < 60 && px.Blue < 60))
        {
            var px = restored.GetPixel(restored.Width - 2, restored.Height - 2);
            Assert.True(px.Red < 60 && px.Green < 60 && px.Blue < 60,
                $"expected dark theme background, got {px}");
        }

        window.Close();
    }

    /// <summary>OSC 4 palette mutation bumps ColorVersion (renderer cache key) without text disturbance.</summary>
    [AvaloniaFact]
    public void Osc4_PaletteChange_RepaintsWithoutCrash()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 320, Height = 240 };
        window.Show();
        control.Measure(new Size(320, 240));
        control.Arrange(new Rect(0, 0, 320, 240));

        // Red palette entry 1 + red text using it; frame must render (no exception).
        Feed(bridge, "\x1b]4;1;#ff0000\x07\x1b[31mRED\x1b[0m");
        bridge.MarkDirty();
        using var frame = Capture(window);
        Assert.True(frame.Width > 0);

        window.Close();
    }
}