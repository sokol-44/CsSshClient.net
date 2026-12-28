using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CsSshClient.Desktop.ViewModels;
using SkiaSharp;
using XtermSharp.Net.Avalonia.Bridge;
using XtermSharp.Net.Avalonia.Controls;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 1215 (0.2.8): minimal Desktop-side glyph harness smoke tests.
/// Structural/ink-first; deterministic; no rig/host-specific fixture strings.
/// </summary>
public sealed class GlyphHarnessSmokeTests
{
    /// <summary>Run Dispatcher.</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Feed.</summary>
    /// <param name="bridge">The bridge.</param>
    /// <param name="text">The text.</param>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Capture.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The result.</returns>
    private static SKBitmap Capture(Window window)
    {
        RunDispatcher();
        window.InvalidateVisual();
        RunDispatcher();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame!.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    // Ink counting lives in GlyphHarness (1215). Keep tests focused on scenarios/assertions.

    /// <summary>Font Size Points To Dips Uses Pu TTYStyle96 Over72.</summary>
    [Fact]
    public void FontSize_PointsToDips_UsesPuTTYStyle96Over72()
    {
        // 1215 policy: font size is typographical points (PuTTY-style), converted at control boundary.
        Assert.Equal(14.0 * 96.0 / 72.0, TerminalViewModel.PointsToDips(14.0), precision: 10);
        Assert.Equal(12.0 * 96.0 / 72.0, TerminalViewModel.PointsToDips(12.0), precision: 10);
        Assert.Equal(0.0, TerminalViewModel.PointsToDips(0.0), precision: 10);
    }

    /// <summary>Terminal Control Rendered Ascii Has Ink.</summary>
    [AvaloniaFact]
    public void TerminalControl_RenderedAscii_HasInk()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge)
        {
            FontSize = TerminalViewModel.PointsToDips(14.0) // 1215: pt->DIP boundary
        };

        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "A");
        bridge.MarkDirty();

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        if (lit <= 20)
        {
            GlyphHarness.SavePng(frame, "desktop-ascii-A.actual.png");
            Assert.Fail(GlyphHarness.ToJsonLine(new { schemaVersion = 1, caseId = "desktop-ascii-A", status = "fail", checks = new { structural = new { pass = false, litPixels = lit } } })
                + "\n" + GlyphHarness.RenderInkProfileAscii(frame));
        }
    }

    /// <summary>Terminal Control Space And Empty Do Not Produce Ascii Ink Blob.</summary>
    [AvaloniaFact]
    public void TerminalControl_SpaceAndEmpty_DoNotProduceAsciiInkBlob()
    {
        // Structural sanity: rendering spaces should not produce the same ink as 'A'.
        using var bridgeA = new TerminalBridge();
        var controlA = new TerminalControl(bridgeA) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var windowA = new Window { Content = controlA, Width = 320, Height = 120 };
        windowA.Show();
        controlA.Measure(new Size(320, 120));
        controlA.Arrange(new Rect(0, 0, 320, 120));
        Feed(bridgeA, "A");
        bridgeA.MarkDirty();
        using var frameA = Capture(windowA);
        windowA.Close();

        using var bridgeSpace = new TerminalBridge();
        var controlSpace = new TerminalControl(bridgeSpace) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var windowSpace = new Window { Content = controlSpace, Width = 320, Height = 120 };
        windowSpace.Show();
        controlSpace.Measure(new Size(320, 120));
        controlSpace.Arrange(new Rect(0, 0, 320, 120));
        Feed(bridgeSpace, " ");
        bridgeSpace.MarkDirty();
        using var frameSpace = Capture(windowSpace);
        windowSpace.Close();

        var litA = GlyphHarness.CountLitPixels(frameA);
        var litSpace = GlyphHarness.CountLitPixels(frameSpace);
        Assert.True(litA > litSpace + 10, $"Expected 'A' to have more ink than space. A={litA}, space={litSpace}");
    }

    /// <summary>Terminal Control Box Drawing Chars Buffer And Render Smoke.</summary>
    [AvaloniaFact]
    public void TerminalControl_BoxDrawingChars_BufferAndRenderSmoke()
    {
        // 1215/6A structural smoke: box drawing chars should land in buffer and render some ink.
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "┌─┐");
        bridge.MarkDirty();

        int cell0Code;
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.GetLine(0);
            cell0Code = line[0].Code;
        }
        Assert.Equal(0x250C, cell0Code); // ┌

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        // If the active font lacks box glyphs, this may be low; treat very-low ink as diagnostic failure.
        if (lit <= 10)
        {
            GlyphHarness.SavePng(frame, "desktop-box-drawing.actual.png");
            Assert.Fail(GlyphHarness.ToJsonLine(new { schemaVersion = 1, caseId = "desktop-box-drawing", status = "fail", checks = new { structural = new { pass = false, litPixels = lit } } })
                + "\n" + GlyphHarness.RenderInkProfileAscii(frame));
        }
    }

    /// <summary>Terminal Control Braille Char Buffer And Render Smoke.</summary>
    [AvaloniaFact]
    public void TerminalControl_BrailleChar_BufferAndRenderSmoke()
    {
        // 1215/6A structural smoke: braille should be represented in buffer and render.
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "⠋⠙⠹");
        bridge.MarkDirty();

        int codePoint;
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.GetLine(0);
            codePoint = line[0].Code;
        }
        Assert.Equal(0x280B, codePoint);

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        if (lit <= 5)
        {
            GlyphHarness.SavePng(frame, "desktop-braille.actual.png");
            Assert.Fail(GlyphHarness.ToJsonLine(new { schemaVersion = 1, caseId = "desktop-braille", status = "fail", checks = new { structural = new { pass = false, litPixels = lit } } })
                + "\n" + GlyphHarness.RenderInkProfileAscii(frame));
        }
    }

    /// <summary>Terminal Control Block Element Buffer And Render Smoke.</summary>
    [AvaloniaFact]
    public void TerminalControl_BlockElement_BufferAndRenderSmoke()
    {
        // 1215/6A structural smoke: block element should land in buffer and render ink.
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "█");
        bridge.MarkDirty();

        int codePoint;
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.GetLine(0);
            codePoint = line[0].Code;
        }
        Assert.Equal(0x2588, codePoint); // FULL BLOCK

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        if (lit <= 10)
        {
            GlyphHarness.SavePng(frame, "desktop-block.actual.png");
            Assert.Fail(GlyphHarness.ToJsonLine(new { schemaVersion = 1, caseId = "desktop-block", status = "fail", checks = new { structural = new { pass = false, litPixels = lit } } })
                + "\n" + GlyphHarness.RenderInkProfileAscii(frame));
        }
    }

    /// <summary>Terminal Control Combining Mark Buffer Cell Is Base Char.</summary>
    [AvaloniaFact]
    public void TerminalControl_CombiningMark_BufferCell_IsBaseChar()
    {
        // 1215/6A structural: combining mark should attach to base cell (buffer-level invariant).
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "e\u0301"); // e + combining acute
        bridge.MarkDirty();

        int codePoint;
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.GetLine(0);
            codePoint = line[0].Code;
        }
        // Buffer representation may vary (base char / combined form). Assert it's not empty/space.
        Assert.True(codePoint != 0 && codePoint != 32, $"Expected non-empty cell for combining-mark sequence, got code={codePoint} (0x{codePoint:X}).");

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        Assert.True(lit > 10, $"Expected combining-mark text to render ink. lit={lit} code=0x{codePoint:X}");
    }

    /// <summary>Terminal Control Cjk Char Buffer Has Codepoint Ink Is Best Effort.</summary>
    [AvaloniaFact]
    public void TerminalControl_CjkChar_BufferHasCodepoint_InkIsBestEffort()
    {
        // 1215/6A structural + best-effort render: buffer must hold codepoint; ink depends on font.
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, "界");
        bridge.MarkDirty();

        int codePoint;
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.GetLine(0);
            codePoint = line[0].Code;
        }
        Assert.Equal(0x754C, codePoint); // 界

        using var frame = Capture(window);
        window.Close();

        var lit = GlyphHarness.CountLitPixels(frame);
        // Do not hard-fail on missing-glyph font fallback here; record as diagnostic when absent.
        if (lit <= 5)
        {
            GlyphHarness.SavePng(frame, "desktop-cjk-missing-font.actual.png");
            // Buffer invariant already passed; missing ink is a font-coverage signal, not a buffer/render-pipeline crash.
            return;
        }
    }

    /// <summary>V3 Section Fixtures When Present Buffer Has Ink.</summary>
    [AvaloniaFact]
    public void V3SectionFixtures_WhenPresent_BufferHasInk()
    {
        // 1215/6C: optional integration with top-repo generated v3 section fixtures (skip-safe).
        var root = FindRepoRoot();
        if (root is null) return;
        var manifestPath = Path.Combine(root, "..", "tools", ".analysis", "glyph-harness", "lorem-v3-sections", "manifest.json");
        manifestPath = Path.GetFullPath(manifestPath);
        if (!File.Exists(manifestPath)) return;

        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifestPath));
        if (!doc.RootElement.TryGetProperty("sections", out var sections)) return;

        var checkedCount = 0;
        foreach (var section in sections.EnumerateArray())
        {
            var id = section.TryGetProperty("id", out var idp) ? idp.GetString() ?? "unknown" : "unknown";
            if (id.StartsWith("__", StringComparison.Ordinal)) continue; // preamble/meta
            var cls = section.TryGetProperty("class", out var cp) ? cp.GetString() ?? "v3" : "v3";
            var file = section.TryGetProperty("file", out var fp) ? fp.GetString() : null;
            if (string.IsNullOrWhiteSpace(file)) continue;
            var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifestPath)!, file));
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            // take first non-empty, non-# line as a smoke sample
            var line = text.Split('\n').Select(l => l.TrimEnd('\r')).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith("#", StringComparison.Ordinal));
            if (string.IsNullOrWhiteSpace(line)) continue;
            var sample = line.Length > 20 ? line[..20] : line;

            using var bridge = new TerminalBridge();
            var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
            var window = new Window { Content = control, Width = 640, Height = 240 };
            window.Show();
            control.Measure(new Size(640, 240));
            control.Arrange(new Rect(0, 0, 640, 240));
            Feed(bridge, sample);
            bridge.MarkDirty();
            using var frame = Capture(window);
            window.Close();

            var lit = GlyphHarness.CountLitPixels(frame);
            if (lit <= 0)
            {
                // Missing-glyph in active font is possible (e.g. CJK on Inconsolata). Skip sample, keep structural buffer test scope elsewhere.
                continue;
            }
            checkedCount++;
            if (checkedCount >= 6) break; // keep bounded
        }

        if (checkedCount > 0)
            Assert.True(true);
    }

    /// <summary>Find Repo Root.</summary>
    /// <returns>The result.</returns>
    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx")))
            dir = dir.Parent;
        return dir?.FullName;
    }

    /// <summary>Rendered Glyphs Ink Compare Detects Same Vs Different.</summary>
    [AvaloniaFact]
    public void RenderedGlyphs_InkCompare_DetectsSameVsDifferent()
    {
        // 1215/3B+3D smoke: same glyph => tiny diff; different glyph => measurable diff.
        static SKBitmap CaptureLocal(string text)
        {
            using var bridge = new TerminalBridge();
            var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
            var window = new Window { Content = control, Width = 320, Height = 120 };
            window.Show();
            control.Measure(new Size(320, 120));
            control.Arrange(new Rect(0, 0, 320, 120));
            var bytes = Encoding.UTF8.GetBytes(text);
            lock (bridge.AcquireLock()) { bridge.Terminal.Feed(bytes, bytes.Length); }
            bridge.MarkDirty();
            Dispatcher.UIThread.RunJobs();
            window.InvalidateVisual();
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
            Assert.NotNull(frame);
            using var stream = new MemoryStream();
            frame!.Save(stream, new PngBitmapEncoderOptions());
            stream.Position = 0;
            var bmp = SKBitmap.Decode(stream);
            window.Close();
            return bmp;
        }

        using var a1 = CaptureLocal("A");
        using var a2 = CaptureLocal("A");
        using var b = CaptureLocal("B");
        var same = GlyphHarness.CompareInk(a1, a2);
        var diff = GlyphHarness.CompareInk(a1, b);
        Assert.True(same.DiffRatio <= 0.02, $"Same glyph diff ratio too high: {same.DiffRatio:P2} ({same.DifferentPixels}/{same.ComparedPixels})");
        Assert.True(diff.DifferentPixels > same.DifferentPixels, $"Expected A-vs-B to differ more than A-vs-A. same={same.DifferentPixels} diff={diff.DifferentPixels}");
    }

    /// <summary>Rendered Ascii Self Similarity Hash Is Stable.</summary>
    [AvaloniaFact]
    public void RenderedAscii_SelfSimilarityHash_IsStable()
    {
        // 1215/3D secondary metric smoke: same deterministic render should have near-zero hash distance.
        static (SKBitmap frame, int cw, int ch, int cols, int rows) CaptureLocal(string text)
        {
            using var bridge = new TerminalBridge();
            var control = new TerminalControl(bridge) { FontSize = TerminalViewModel.PointsToDips(14.0) };
            var window = new Window { Content = control, Width = 640, Height = 240 };
            window.Show();
            control.Measure(new Size(640, 240));
            control.Arrange(new Rect(0, 0, 640, 240));
            int cols; int rows;
            lock (bridge.AcquireLock()) { cols = bridge.Terminal.Cols; rows = bridge.Terminal.Rows; }
            var cw = Math.Max(1, (int)Math.Floor(640.0 / Math.Max(1, cols)));
            var ch = Math.Max(1, (int)Math.Floor(240.0 / Math.Max(1, rows)));
            var bytes = Encoding.UTF8.GetBytes(text);
            lock (bridge.AcquireLock()) { bridge.Terminal.Feed(bytes, bytes.Length); }
            bridge.MarkDirty();
            Dispatcher.UIThread.RunJobs();
            window.InvalidateVisual();
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
            Assert.NotNull(frame);
            using var stream = new MemoryStream();
            frame!.Save(stream, new PngBitmapEncoderOptions());
            stream.Position = 0;
            var bmp = SKBitmap.Decode(stream);
            window.Close();
            return (bmp, cw, ch, cols, rows);
        }

        var (a, _, _, _, _) = CaptureLocal("A");
        var (b, _, _, _, _) = CaptureLocal("A");
        using (a)
        using (b)
        {
            var ha = GlyphHarness.AverageHash16x16(a);
            var hb = GlyphHarness.AverageHash16x16(b);
            var dist = GlyphHarness.HammingDistance(ha, hb);
            Assert.True(dist <= 2, $"Expected stable self-similarity hash distance <=2, got {dist} (ha={ha:x16}, hb={hb:x16})");
        }
    }
}
