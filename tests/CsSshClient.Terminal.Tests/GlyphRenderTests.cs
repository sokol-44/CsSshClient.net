using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using CsSshClient.Core.Services;
using CsSshClient.Terminal.Bridge;
using CsSshClient.Terminal.Controls;

namespace CsSshClient.Terminal.Tests;

/// <summary>
/// 0.1.37 T1: baseline glyph-render capture. The real-host bug copies the right
/// text but paints rectangles, so the buffer is not the right place to look —
/// this test captures actual Skia pixels and the font-resolution diagnostics.
/// </summary>
public sealed class GlyphRenderTests
{
    /// <summary>Real-host banner from the 0.1.37 report (ASCII only).</summary>
    private const string Sample = "Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_D";

    /// <summary>Feeds text into the engine under the terminal lock (mirror of ColorRenderTests).</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Gitignored capture directory, resolved by walking up to the solution root.</summary>
    private static string CaptureDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx")))
            {
                dir = dir.Parent;
            }

            var path = Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "tools", ".rig", "render");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    /// <summary>Captures one headless frame after forcing a fresh render pass.</summary>
    private static SkiaSharp.SKBitmap Capture(Window window)
    {
        // The headless compositor can hand back the previous frame right after
        // InvalidateVisual, so run the dispatcher on both sides of the invalidation.
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        window.InvalidateVisual();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame!.Save(stream, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        stream.Position = 0;
        return SkiaSharp.SKBitmap.Decode(stream);
    }

    /// <summary>Captures the sample banner as PNG and asserts glyph pixels exist.</summary>
    [AvaloniaFact]
    public void SampleText_CapturesPngWithGlyphPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, Sample);
        var rowText = bridge.Terminal.Buffer.Lines[0].TranslateToString(true).ToString();
        Assert.Equal(Sample, rowText);
        bridge.MarkDirty();
        using var frame = Capture(window);

        var path = Path.Combine(CaptureDirectory, "baseline-sample.png");
        // SkiaSharp encodes via SKImage/SKData (verified in /mono/skiasharp docs);
        // SKBitmap has no Stream.Save overload in this version.
        using var image = SkiaSharp.SKImage.FromBitmap(frame);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());

        // Count lit pixels in the first screen rows: background is #1E1E1E,
        // foreground #D4D4D4. A tofu/stroke-only frame still lights some pixels,
        // but a completely blank/glyphless frame cannot pass this baseline.
        var lit = 0;
        for (var y = 0; y < Math.Min(80, frame.Height); y++)
        {
            for (var x = 0; x < Math.Min(600, frame.Width); x++)
            {
                var px = frame.GetPixel(x, y);
                if (px.Red > 60 || px.Green > 60 || px.Blue > 60)
                {
                    lit++;
                }
            }
        }

        Assert.True(lit > 100, $"expected glyph pixels in first rows, got {lit}; PNG={path}");
        Assert.True(File.Exists(path));
        window.Close();
    }

    /// <summary>RebuildFont emits the resolved family/source and cell metrics.</summary>
    [AvaloniaFact]
    public void RebuildFont_EmitsResolvedFamilyAndMetrics()
    {
        using var bridge = new TerminalBridge();
        var lines = new List<string>();
        void Sink(int level, string message) { lock (lines) lines.Add(message); }

        var oldLevel = DebugLog.Level;
        DebugLog.Level = DiagnosticLevel.Detailed;
        DebugLog.AddSink(Sink);
        try
        {
            var control = new TerminalControl(bridge);
            Assert.NotNull(control);
        }
        finally
        {
            DebugLog.Level = oldLevel;
            DebugLog.RemoveSink(Sink);
        }

        Assert.Contains(lines, l => l.StartsWith("terminal font family=", StringComparison.Ordinal)
            && l.Contains("source=", StringComparison.Ordinal)
            && l.Contains("cell=", StringComparison.Ordinal));
    }

    /// <summary>
    /// NStack's Rune.ToString() pads ASCII to 4 UTF-16 chars with NULs — the
    /// 0.1.37 tofu-box root cause. Converting Code yields exactly one char.
    /// </summary>
    [AvaloniaFact]
    public void CellCode_ConvertFromUtf32_YieldsSingleCharWithoutNuls()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "L");
        var cell = bridge.Terminal.Buffer.Lines[0][0];
        var padded = cell.Rune.ToString();
        Assert.Contains('\0', padded); // pins the upstream quirk the renderer must avoid
        var converted = char.ConvertFromUtf32(cell.Code);
        Assert.Equal("L", converted);
        Assert.DoesNotContain('\0', converted);
    }

    /// <summary>
    /// Adjacent identical glyphs must have identical pixels. Before the 0.1.37
    /// fix every letter was followed by 3 NUL tofu boxes, so this comparison fails.
    /// </summary>
    [AvaloniaFact]
    public void RepeatedGlyphs_OnePerCell_NoTofuBoxes()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "LLLLLLLLLL");
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));
        bridge.MarkDirty();
        using var frame = Capture(window);

        var cols = Math.Max(1, bridge.Terminal.Cols);
        var rows = Math.Max(1, bridge.Terminal.Rows);
        var cw = (int)Math.Round(frame.Width / (double)cols);
        var ch = (int)Math.Round(frame.Height / (double)rows);

        for (var cell = 1; cell < 4; cell++)
        {
            for (var y = 0; y < ch; y++)
            {
                for (var x = 0; x < cw; x++)
                {
                    var first = frame.GetPixel(x, y);
                    var next = frame.GetPixel(cell * cw + x, y);
                    Assert.True(first == next,
                        $"cell 0 and cell {cell} differ at ({x},{y}): {first} vs {next}");
                }
            }
        }

        window.Close();
    }
}
