using System.Text;
using LightSshClient.Terminal.Bridge;
using XtermSharp;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Milestone 5: engine-level character handling — wcwidth for CJK (vendor edit
/// replaced the hardcoded width 1), combining marks, and SGR attribute encoding
/// the renderer relies on (INVERSE/BLINK flags, fg/bg swap indices).
/// </summary>
public sealed class WideCharTests
{
    /// <summary>Feeds text through a bare bridge (no session needed for engine tests).</summary>
    private static TerminalBridge Feed(string text)
    {
        var bridge = new TerminalBridge();
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }

        return bridge;
    }

    /// <summary>CJK glyphs occupy 2 cells with a zero-width spacer behind them.</summary>
    [Fact]
    public void CjkGlyph_OccupiesTwoCells()
    {
        using var bridge = Feed("漢字");
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            Assert.Equal(2, line[0].Width);
            Assert.Equal(0, line[1].Width); // spacer
            Assert.Equal(2, line[2].Width);
            Assert.Equal(0, line[3].Width);
            Assert.Equal(4, bridge.Terminal.Buffer.X); // cursor advanced 4 columns
        }
    }

    /// <summary>ASCII around wide chars keeps single-cell widths (no regression).</summary>
    [Fact]
    public void AsciiAndWide_MixedWidths()
    {
        using var bridge = Feed("a漢b");
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            Assert.Equal(1, line[0].Width);
            Assert.Equal(2, line[1].Width);
            Assert.Equal(0, line[2].Width);
            Assert.Equal(1, line[3].Width);
            Assert.Equal(4, bridge.Terminal.Buffer.X);
        }
    }

    /// <summary>Combining accent merges into the previous cell (zero advance).</summary>
    [Fact]
    public void CombiningMark_MergesIntoPreviousCell()
    {
        using var bridge = Feed("e\u0301x"); // e + acute accent + x
        lock (bridge.AcquireLock())
        {
            Assert.Equal(2, bridge.Terminal.Buffer.X); // é is one cell, x is one cell
        }
    }

    /// <summary>Box-drawing characters are single-width (htop/tmux borders).</summary>
    [Fact]
    public void BoxDrawing_SingleWidth()
    {
        using var bridge = Feed("┌─┐│└─┘");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(7, bridge.Terminal.Buffer.X);
            Assert.Equal(1, bridge.Terminal.Buffer.Lines[0][0].Width);
        }
    }

    /// <summary>Wide glyph at the last column wraps instead of splitting across lines.</summary>
    [Fact]
    public void WideGlyph_AtLineEnd_Wraps()
    {
        using var bridge = new TerminalBridge(new TerminalOptions { Cols = 4, Rows = 5, Scrollback = 10 });
        var bytes = Encoding.UTF8.GetBytes("abc漢");
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
            // 'abc' fills cols 0-2; 漢 needs cols 3-4 → wraps to next line cols 0-1.
            Assert.Equal(2, bridge.Terminal.Buffer.X);
            Assert.Equal(1, bridge.Terminal.Buffer.Y);
            Assert.Equal(2, bridge.Terminal.Buffer.Lines[1][0].Width);
        }
    }

    /// <summary>Extracted text skips wide-glyph spacers (copy/paste fidelity).</summary>
    [Fact]
    public void TranslateToString_SkipsWideSpacers()
    {
        using var bridge = Feed("a漢b");
        lock (bridge.AcquireLock())
        {
            var text = bridge.Terminal.Buffer.Lines[0].TranslateToString(true).ToString();
            Assert.Equal("a漢b", text); // no U+0200 spacer garbage
        }
    }

    /// <summary>SGR 7 (INVERSE) sets the flag bit the renderer swaps colors on.</summary>
    [Fact]
    public void InverseVideo_SetsFlag()
    {
        using var bridge = Feed("\x1b[7mX");
        lock (bridge.AcquireLock())
        {
            var attr = bridge.Terminal.Buffer.Lines[0][0].Attribute;
            Assert.True(((FLAGS)(attr >> 18)).HasFlag(FLAGS.INVERSE));
        }
    }

    /// <summary>SGR 5 (BLINK) sets the flag bit the renderer's blink phase gates on.</summary>
    [Fact]
    public void Blink_SetsFlag()
    {
        using var bridge = Feed("\x1b[5mX");
        lock (bridge.AcquireLock())
        {
            var attr = bridge.Terminal.Buffer.Lines[0][0].Attribute;
            Assert.True(((FLAGS)(attr >> 18)).HasFlag(FLAGS.BLINK));
        }
    }

    /// <summary>256-color SGR 38;5;n lands in the fg index field (bits 9-17).</summary>
    [Fact]
    public void Color256_EncodesForegroundIndex()
    {
        using var bridge = Feed("\x1b[38;5;196mX");
        lock (bridge.AcquireLock())
        {
            var attr = bridge.Terminal.Buffer.Lines[0][0].Attribute;
            Assert.Equal(196, (attr >> 9) & 0x1FF);
        }
    }
}
