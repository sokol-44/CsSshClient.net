using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// Minimal 1215 glyph harness helpers for CsSshClient.Desktop.Tests.
/// Structural/ink-first; JSON + human summary for agent-readable failures.
/// </summary>
internal static class GlyphHarness
{
    /// <summary>Count Lit Pixels.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="threshold">The threshold.</param>
    /// <returns>The result.</returns>
    public static int CountLitPixels(SKBitmap bitmap, byte threshold = 30)
    {
        var lit = 0;
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (p.Red > threshold || p.Green > threshold || p.Blue > threshold)
                    lit++;
            }
        return lit;
    }

    /// <summary>Count Cell Ink.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="cellX">The cell x.</param>
    /// <param name="cellY">The cell y.</param>
    /// <param name="cellW">The cell w.</param>
    /// <param name="cellH">The cell h.</param>
    /// <param name="threshold">The threshold.</param>
    /// <returns>The result.</returns>
    public static int CountCellInk(SKBitmap bitmap, int cellX, int cellY, int cellW, int cellH, byte threshold = 30)
    {
        var x0 = cellX * cellW;
        var y0 = cellY * cellH;
        var x1 = Math.Min(bitmap.Width, x0 + cellW);
        var y1 = Math.Min(bitmap.Height, y0 + cellH);
        var lit = 0;
        for (var y = Math.Max(0, y0); y < y1; y++)
            for (var x = Math.Max(0, x0); x < x1; x++)
            {
                var p = bitmap.GetPixel(x, y);
                if (p.Red > threshold || p.Green > threshold || p.Blue > threshold)
                    lit++;
            }
        return lit;
    }

    /// <summary>Render Ink Profile Ascii.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="threshold">The threshold.</param>
    /// <param name="maxCols">The max cols.</param>
    /// <param name="maxRows">The max rows.</param>
    /// <returns>The result.</returns>
    public static string RenderInkProfileAscii(SKBitmap bitmap, byte threshold = 30, int maxCols = 80, int maxRows = 24)
    {
        // Downsample to a coarse ASCII map for agent-readable failure context.
        var cols = Math.Clamp(bitmap.Width, 1, maxCols);
        var rows = Math.Clamp(bitmap.Height, 1, maxRows);
        var sb = new StringBuilder();
        for (var ry = 0; ry < rows; ry++)
        {
            var y0 = ry * bitmap.Height / rows;
            var y1 = Math.Max(y0 + 1, (ry + 1) * bitmap.Height / rows);
            for (var rx = 0; rx < cols; rx++)
            {
                var x0 = rx * bitmap.Width / cols;
                var x1 = Math.Max(x0 + 1, (rx + 1) * bitmap.Width / cols);
                var lit = 0;
                var total = 0;
                for (var y = y0; y < y1 && y < bitmap.Height; y++)
                    for (var x = x0; x < x1 && x < bitmap.Width; x++)
                    {
                        total++;
                        var p = bitmap.GetPixel(x, y);
                        if (p.Red > threshold || p.Green > threshold || p.Blue > threshold) lit++;
                    }
                var ratio = total == 0 ? 0 : (double)lit / total;
                sb.Append(ratio switch { <= 0.01 => '.', <= 0.10 => ':', <= 0.30 => '*', <= 0.60 => 'o', _ => '#' });
            }
            if (ry + 1 < rows) sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>To Json Line.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The result.</returns>
    public static string ToJsonLine(object report) => JsonSerializer.Serialize(report);

    /// <summary>Artifact Dir.</summary>
    /// <returns>The result.</returns>
    public static string ArtifactDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx")))
            dir = dir.Parent;
        var path = Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "artifacts", "glyph-harness");
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Save Png.</summary>
    /// <param name="bitmap">The bitmap.</param>
    /// <param name="name">The name.</param>
    public static void SavePng(SKBitmap bitmap, string name)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(ArtifactDir(), name), data.ToArray());
    }

    /// <summary>
    /// Simple 16x16 average-luminance hash (aHash-like). Secondary metric (1215/3D).
    /// </summary>
    public static ulong AverageHash16x16(SKBitmap bitmap)
    {
        const int n = 16;
        var values = new byte[n * n];
        var sum = 0;
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var sx = x * bitmap.Width / n;
                var sy = y * bitmap.Height / n;
                var p = bitmap.GetPixel(Math.Clamp(sx, 0, bitmap.Width - 1), Math.Clamp(sy, 0, bitmap.Height - 1));
                var lum = (byte)((p.Red * 30 + p.Green * 59 + p.Blue * 11) / 100);
                values[y * n + x] = lum;
                sum += lum;
            }
        var avg = sum / (n * n);
        ulong hash = 0;
        for (var i = 0; i < 64; i++)
            if (values[i] >= avg) hash |= 1UL << i;
        // fold 256 bits into 64 by XORing 4 chunks
        for (var chunk = 1; chunk < 4; chunk++)
        {
            ulong part = 0;
            for (var i = 0; i < 64; i++)
                if (values[chunk * 64 + i] >= avg) part |= 1UL << i;
            hash ^= part;
        }
        return hash;
    }

    /// <summary>Hamming Distance.</summary>
    /// <param name="a">The a.</param>
    /// <param name="b">The b.</param>
    /// <returns>The result.</returns>
    public static int HammingDistance(ulong a, ulong b)
    {
        var v = a ^ b;
        var count = 0;
        while (v != 0) { count++; v &= v - 1; }
        return count;
    }

    /// <summary>Tests for ink compare result.</summary>
    public sealed record InkCompareResult(int ComparedPixels, int DifferentPixels, int AInkPixels, int BInkPixels, double DiffRatio, double AInkRatio, double BInkRatio);

    /// <summary>Simple normalized ink-mask comparison (1215/3B). Not pixel-perfect cross-OS identity.</summary>
    public static InkCompareResult CompareInk(SKBitmap a, SKBitmap b, byte threshold = 30)
    {
        var w = Math.Min(a.Width, b.Width);
        var h = Math.Min(a.Height, b.Height);
        var compared = 0;
        var different = 0;
        var aInk = 0;
        var bInk = 0;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                compared++;
                var pa = a.GetPixel(x, y);
                var pb = b.GetPixel(x, y);
                var la = pa.Red > threshold || pa.Green > threshold || pa.Blue > threshold;
                var lb = pb.Red > threshold || pb.Green > threshold || pb.Blue > threshold;
                if (la) aInk++;
                if (lb) bInk++;
                if (la != lb) different++;
            }
        return new InkCompareResult(compared, different, aInk, bInk,
            compared == 0 ? 0 : (double)different / compared,
            compared == 0 ? 0 : (double)aInk / compared,
            compared == 0 ? 0 : (double)bInk / compared);
    }
}
