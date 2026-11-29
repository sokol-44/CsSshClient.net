using System.Text;
using LightSshClient.Terminal.Bridge;
using XtermSharp;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T9: vttest menu-2 screen features as offline unit tests — SGR
/// distinctness matrix (items 16–47: bold/underline/blink/inverse combos must
/// encode to distinct attribute values), wrap mode (5), tab set/reset (6),
/// origin mode (15), save/restore cursor (48–50). Rig counterpart:
/// RigProbe vttest-menu2. Governing spec:
/// docs/prompt/0.1.0/03-terminal-and-skia-rendering.md.
/// </summary>
public sealed class VttestScreenTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Snapshot of one buffer row as trimmed text.</summary>
    private static string Row(TerminalBridge bridge, int y)
    {
        lock (bridge.AcquireLock())
        {
            return bridge.Terminal.Buffer.Lines[y].TranslateToString(true).ToString() ?? string.Empty;
        }
    }

    /// <summary>
    /// SGR matrix (vttest items 16–31 / 32–47): all 16 combinations of
    /// bold(1)/underline(4)/blink(5)/inverse(7) must produce DISTINCT flag
    /// encodings — the renderer keys every visual variant off these bits.
    /// Light/dark background is a palette concern (?5h), not an attribute one.
    /// </summary>
    [Fact]
    public void SgrMatrix_All16FlagCombos_DistinctAttributes()
    {
        var seen = new Dictionary<int, int>();
        using var bridge = new TerminalBridge();
        for (var combo = 0; combo < 16; combo++)
        {
            // Build the SGR parameter list for this combination.
            var sgr = new StringBuilder("\x1b[0");
            if ((combo & 1) != 0) sgr.Append(";1"); // bold
            if ((combo & 2) != 0) sgr.Append(";4"); // underline
            if ((combo & 4) != 0) sgr.Append(";5"); // blink
            if ((combo & 8) != 0) sgr.Append(";7"); // inverse
            sgr.Append('m');
            Feed(bridge, sgr.ToString() + "X");

            int flags;
            lock (bridge.AcquireLock())
            {
                var t = bridge.Terminal;
                flags = t.Buffer.Lines[t.Buffer.Y][t.Buffer.X - 1].Attribute >> 18;
            }

            Assert.Equal(combo, flags); // FLAGS bit order == SGR combo order
            Assert.False(seen.TryGetValue(flags, out var prior),
                $"combo {combo} collides with combo {prior} (flags={flags})");
            seen[flags] = combo;
            Feed(bridge, "\r\n");
        }

        Assert.Equal(16, seen.Count);
    }

    /// <summary>SGR reset (0m / empty params m) clears every flag — vttest vanilla row.</summary>
    [Fact]
    public void SgrReset_ClearsAllFlags_IncludingEmptyParam()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[1;4;5;7mA\x1b[0mB\x1b[1;4;5;7mC\x1b[mD");
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            Assert.True((line[0].Attribute >> 18) != 0);
            Assert.Equal(0, line[1].Attribute >> 18);
            Assert.True((line[2].Attribute >> 18) != 0);
            Assert.Equal(0, line[3].Attribute >> 18); // empty param == 0
        }
    }

    /// <summary>vttest item 5: wrap mode ON — three identical full-width star lines, no gaps.</summary>
    [Fact]
    public void WrapMode_On_ThreeIdenticalStarLines()
    {
        using var bridge = new TerminalBridge();
        var stars = new string('*', 80);
        Feed(bridge, "\x1b[?7h" + stars + "\x1b[3;1H" + stars + "\x1b[5;1H" + stars);
        Assert.Equal(stars, Row(bridge, 0));
        Assert.Equal(stars, Row(bridge, 2));
        Assert.Equal(stars, Row(bridge, 4));
    }

    /// <summary>vttest item 5 unhappy: wrap mode OFF (?7l) truncates at the right margin.</summary>
    [Fact]
    public void WrapMode_Off_OverlongLineDoesNotWrap()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[?7l" + new string('*', 100));
        Assert.Equal(new string('*', 80), Row(bridge, 0));
        Assert.Equal(string.Empty, Row(bridge, 1).Trim());
    }

    /// <summary>
    /// vttest item 6: tab set (ESC H) at columns 3,6,9... then TSC clear (0g) /
    /// clear-all (3g/2g) — tab movement must land on the configured stops.
    /// </summary>
    [Fact]
    public void TabStops_SetAndClear_MovementFollows()
    {
        using var bridge = new TerminalBridge();
        // Clear all stops, set stops every 3 columns (vttest pattern).
        Feed(bridge, "\x1b[3g\x1b[1;1H");
        for (var i = 0; i < 5; i++) Feed(bridge, "\x1b[3C\x1bH");
        // From col 0, tabs must land at 3,6,9,12,15 (0-based).
        Feed(bridge, "\x1b[1;1H");
        for (var i = 0; i < 5; i++) Feed(bridge, "\t");
        lock (bridge.AcquireLock()) Assert.Equal(15, bridge.Terminal.Buffer.X);

        // Clear-all then tab → next default stop is the right margin behavior:
        // with no stops, tab advances to the last column (xterm: cols-1).
        Feed(bridge, "\x1b[3g\x1b[1;1H\t");
        lock (bridge.AcquireLock()) Assert.Equal(79, bridge.Terminal.Buffer.X);
    }

    /// <summary>vttest item 15: origin mode — CUP is relative to the scroll region.</summary>
    [Fact]
    public void OriginMode_CupRelative_RegionClamp()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[5;15r\x1b[?6h\x1b[1;1HX");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(4, bridge.Terminal.Buffer.Y); // ScrollTop + 0
            Assert.Equal('X', (char)bridge.Terminal.Buffer.Lines[4][0].Code);
        }

        // Beyond-region row clamps to ScrollBottom (xterm behavior).
        Feed(bridge, "\x1b[99;1HY");
        lock (bridge.AcquireLock()) Assert.Equal(14, bridge.Terminal.Buffer.Y);

        // Origin mode OFF: CUP is absolute again ('Z' prints at 0,0; X advances).
        Feed(bridge, "\x1b[?6l\x1b[1;1HZ");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(0, bridge.Terminal.Buffer.Y);
            Assert.Equal('Z', (char)bridge.Terminal.Buffer.Lines[0][0].Code);
        }
    }

    /// <summary>
    /// vttest items 48–50: DECSC/DECRC (ESC 7 / ESC 8) save and restore cursor
    /// position AND attributes — vttest draws stars/lines/diamonds, saves, jumps
    /// to the top to write the A-markers, restores, and continues the pattern.
    /// </summary>
    [Fact]
    public void SaveRestoreCursor_PositionAndAttributes()
    {
        using var bridge = new TerminalBridge();
        // Draw at 10;12 with bold, save, jump home, write marker, restore.
        Feed(bridge, "\x1b[10;12H\x1b[1m*****\x1b" + "7\x1b[1;1H\x1b[mA\x1b" + "8B");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            // Restored position: after the 5 stars at row 9, the cursor sits at
            // col 16; 'B' prints there and advances X to 17.
            Assert.Equal(9, t.Buffer.Y);
            Assert.Equal(17, t.Buffer.X);
            // Restored attribute: bold again (the 'B' cell).
            Assert.True((t.Buffer.Lines[9][16].Attribute >> 18 & (int)FLAGS.BOLD) != 0);
        }
        Assert.Equal("A", Row(bridge, 0).Trim());
    }

    /// <summary>DECSC/DECRC with no prior save restores home + default attrs (xterm).</summary>
    [Fact]
    public void RestoreCursor_NoPriorSave_HomesCursor()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[10;40H\x1b[1m\x1b" + "8");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(0, t.Buffer.Y);
            Assert.Equal(0, t.Buffer.X);
            Assert.Equal(0, t.Buffer.Lines[0][0].Attribute >> 18);
        }
    }

    /// <summary>
    /// Vendor regression (vttest menu 2): null cells (Code 0, placeholder rune
    /// U+0200) must extract as spaces — erase/tab screens leaked 'Ȁ' garbage
    /// into copy/paste text before the TranslateToString fix.
    /// </summary>
    [Fact]
    public void NullCells_ExtractAsSpaces_NotU0200()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "AB\x1b[1;1H\x1b[1X"); // ECH erases 'A' → null cell
        var row = Row(bridge, 0);
        Assert.DoesNotContain('\u0200', row);
        Assert.Equal(" B", row);
    }
}
