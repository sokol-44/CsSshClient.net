using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.39 T8: the tab-strip "+" button must keep its 34x34 hit target with a
/// centred, unclipped glyph. The glyph is wrapped in a <see cref="Viewbox"/>,
/// so the risk is that uniform scaling pushes ink outside the button or off
/// centre at a different DPI. This renders real headless frames at 100% and
/// 150% scaling and measures the ink box instead of trusting the markup.
/// </summary>
public sealed class TabStripGlyphTests
{
    /// <summary>Tab-strip background (#252526); anything brighter inside the button is glyph ink.</summary>
    private static readonly SkiaSharp.SKColor StripBackground = new(0x25, 0x25, 0x26);

    /// <summary>Drains posted dispatcher work (layout and rendering are dispatcher-driven).</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Captures one headless frame after forcing a fresh render pass.</summary>
    private static SkiaSharp.SKBitmap Capture(Window window)
    {
        // The headless compositor can hand back the previous frame right after
        // InvalidateVisual, so pump the dispatcher on both sides of the invalidation.
        RunDispatcher();
        window.InvalidateVisual();
        RunDispatcher();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame!.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SkiaSharp.SKBitmap.Decode(stream);
    }

    /// <summary>Renders the tab strip at the requested DPI and measures the "+" ink box.</summary>
    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public void NewTabGlyph_IsCentredAndUnclipped(double scaling)
    {
        var vm = new MainWindowViewModel(new FakeStorage(), new FakeSessionFactory(), new FakeDialogs());
        var window = new MainWindow { DataContext = vm, Width = 900, Height = 600 };
        window.SetRenderScaling(scaling);
        window.Show();
        RunDispatcher();
        window.Measure(new Size(900, 600));
        window.Arrange(new Rect(0, 0, 900, 600));
        RunDispatcher();

        var button = window.GetVisualDescendants()
            .OfType<Button>()
            .Single(b => (ToolTip.GetTip(b) as string)?.StartsWith("New connection", StringComparison.Ordinal) == true);

        var origin = button.TranslatePoint(default, window);
        Assert.NotNull(origin);
        Assert.Equal(34, button.Bounds.Width, 1);
        Assert.Equal(34, button.Bounds.Height, 1);

        var viewbox = button.GetVisualDescendants().OfType<Viewbox>().First();
        var text = viewbox.GetVisualDescendants().OfType<TextBlock>().First();
        Assert.True(
            viewbox.Bounds.Width > 0 && text.Bounds.Width > 0,
            $"empty glyph layout at {scaling}x: viewbox {viewbox.Bounds}, text {text.Bounds}, " +
            $"desired {text.DesiredSize}, font {text.FontSize}");

        using var frame = Capture(window);
        window.Close();

        // Diagnostic artifact (gitignored): confirms what the headless frame really contains.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CsSshClient.slnx")))
        {
            root = root.Parent;
        }

        var captureDir = Path.Combine(root!.FullName, "tools", ".rig", "render");
        Directory.CreateDirectory(captureDir);
        using (var image = SkiaSharp.SKImage.FromBitmap(frame))
        using (var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
        {
            var name = $"tabstrip-{scaling.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}.png";
            File.WriteAllBytes(Path.Combine(captureDir, name), data.ToArray());
        }

        // Button rectangle in device pixels (DIP bounds scaled by the render factor).
        var left = (int)Math.Round(origin!.Value.X * scaling);
        var top = (int)Math.Round(origin.Value.Y * scaling);
        var right = (int)Math.Round((origin.Value.X + button.Bounds.Width) * scaling);
        var bottom = (int)Math.Round((origin.Value.Y + button.Bounds.Height) * scaling);

        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;
        var ink = 0;
        var brightest = 0;
        var background = (StripBackground.Red + StripBackground.Green + StripBackground.Blue) / 3;
        for (var y = Math.Max(0, top); y < Math.Min(frame.Height, bottom); y++)
        {
            for (var x = Math.Max(0, left); x < Math.Min(frame.Width, right); x++)
            {
                var pixel = frame.GetPixel(x, y);
                var brightness = (pixel.Red + pixel.Green + pixel.Blue) / 3;
                brightest = Math.Max(brightest, brightness);
                if (brightness <= background + 20)
                {
                    continue; // background / border, not glyph ink
                }

                ink++;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        Assert.True(
            ink > 0,
            $"no glyph ink inside the + button at {scaling}x (frame {frame.Width}x{frame.Height}, rect {left},{top}-{right},{bottom}, brightest {brightest})");
        // Unclipped: every lit pixel stays inside the button with a 1 px safety margin.
        Assert.InRange(minX, left + 1, right - 1);
        Assert.InRange(maxX, left + 1, right - 1);
        Assert.InRange(minY, top + 1, bottom - 1);
        Assert.InRange(maxY, top + 1, bottom - 1);

        // Centred: ink box centre within 3 DIPs of the button centre on both axes.
        var tolerance = 3 * scaling;
        var inkCentreX = (minX + maxX) / 2.0;
        var inkCentreY = (minY + maxY) / 2.0;
        var buttonCentreX = (left + right) / 2.0;
        var buttonCentreY = (top + bottom) / 2.0;
        Assert.True(
            Math.Abs(inkCentreX - buttonCentreX) <= tolerance,
            $"glyph off centre horizontally at {scaling}x: ink {inkCentreX}, button {buttonCentreX}");
        Assert.True(
            Math.Abs(inkCentreY - buttonCentreY) <= tolerance,
            $"glyph off centre vertically at {scaling}x: ink {inkCentreY}, button {buttonCentreY}");
    }
}
