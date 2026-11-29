using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Milestone 5: CSI Ps b (REP — repeat preceding graphic character). Upstream
/// never advanced the cursor, which garbled ncurses apps (htop meters). Vendor
/// edit made REP advance and wrap exactly like a normal print.
/// </summary>
public sealed class RepeatCharacterTests
{
    /// <summary>Feeds a sequence through a bare bridge and returns it for assertions.</summary>
    private static TerminalBridge Feed(string text, int cols = 10, int rows = 4)
    {
        var bridge = new TerminalBridge(new XtermSharp.TerminalOptions { Cols = cols, Rows = rows, Scrollback = 10 });
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }

        return bridge;
    }

    /// <summary>REP advances the cursor by the repeat count.</summary>
    [Fact]
    public void Rep_AdvancesCursor()
    {
        using var bridge = Feed("a\x1b[3b");
        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(4, buffer.X); // 'a' + 3 repeats
            var line = buffer.Lines[0];
            for (var c = 0; c < 4; c++)
            {
                Assert.Equal('a', (char)line[c].Code);
            }
        }
    }

    /// <summary>REP default count is 1.</summary>
    [Fact]
    public void Rep_DefaultCountOne()
    {
        using var bridge = Feed("x\x1b[b");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(2, bridge.Terminal.Buffer.X);
        }
    }

    /// <summary>REP past the right margin wraps to the next row (DECAWM).</summary>
    [Fact]
    public void Rep_PastMargin_Wraps()
    {
        // cols=10: 'a' at col 0, repeat 12 → cols 1..9 then wraps to row 1 cols 0..2.
        using var bridge = Feed("a\x1b[12b");
        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(1, buffer.Y);
            Assert.Equal(3, buffer.X);
            Assert.True(buffer.Lines[1].IsWrapped);
            Assert.Equal('a', (char)buffer.Lines[1][0].Code);
            Assert.Equal('a', (char)buffer.Lines[0][9].Code);
        }
    }

    /// <summary>htop pattern: write char, REP a bar, then cursor-addressed text lands correctly.</summary>
    [Fact]
    public void Rep_ThenAbsoluteCursor_TextAligned()
    {
        // "0[" + '|' + REP 5 → bar occupies cols 3..7, cursor at 8; CUP col 9 writes ']'.
        using var bridge = Feed("0[|\x1b[5b\x1b[1;9H]");
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            Assert.Equal('|', (char)line[2].Code);
            Assert.Equal('|', (char)line[7].Code);
            Assert.Equal(']', (char)line[8].Code);
        }
    }

    /// <summary>REP of a wide glyph repeats glyph+spacer pairs and advances 2 cells each.</summary>
    [Fact]
    public void Rep_WideGlyph_RepeatsWithSpacers()
    {
        using var bridge = Feed("漢\x1b[2b", cols: 12);
        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(6, buffer.X); // 3 glyphs × 2 cells
            var line = buffer.Lines[0];
            Assert.Equal(2, line[2].Width);
            Assert.Equal(0, line[3].Width);
            Assert.Equal(0x6F22, line[4].Code);
        }
    }

    /// <summary>REP with no preceding character is a no-op (cursor at column 0).</summary>
    [Fact]
    public void Rep_AtColumnZero_NoOp()
    {
        using var bridge = Feed("\x1b[5b");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(0, bridge.Terminal.Buffer.X);
        }
    }
}