using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T10: vttest menu-3 character sets as offline unit tests — UK pound
/// vs US '#' (items 51–52), SO/SI G1 shift (53), DEC special graphics real
/// U+2500-range glyphs not ASCII simulation (54). Rig counterpart: RigProbe
/// vttest-menu3. Governing spec: docs/prompt/0.1.0/03-terminal-and-skia-rendering.md.
/// </summary>
public sealed class VttestCharsetTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Code point of a cell (0 for null).</summary>
    private static int Cell(TerminalBridge bridge, int y, int x)
    {
        lock (bridge.AcquireLock()) return bridge.Terminal.Buffer.Lines[y][x].Code;
    }

    /// <summary>vttest item 51: UK charset (ESC ( A) maps '#' → pound sterling.</summary>
    [Fact]
    public void UkCharset_HashPrintsPound()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b(A#");
        Assert.Equal(0x00A3, Cell(bridge, 0, 0)); // £
    }

    /// <summary>vttest item 52: US ASCII (ESC ( B) keeps '#' as number sign.</summary>
    [Fact]
    public void UsCharset_HashStaysHash()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b(A#\x1b(B#");
        Assert.Equal(0x00A3, Cell(bridge, 0, 0));
        Assert.Equal('#', Cell(bridge, 0, 1));
    }

    /// <summary>
    /// vttest item 53: SO (0x0E) shifts G1 in, SI (0x0F) shifts G0 back.
    /// Designate DEC graphics into G1 (ESC ) 0), then SO/SI must switch the
    /// active mapping — right columns identical to left.
    /// </summary>
    [Fact]
    public void SoSi_G1Shift_SwitchesMapping()
    {
        using var bridge = new TerminalBridge();
        // G0 = US, G1 = DEC graphics; 'q' → ─ under G1, literal under G0.
        Feed(bridge, "\x1b(B\x1b)0q\x0eq\x0fq");
        Assert.Equal('q', Cell(bridge, 0, 0));    // G0 active
        Assert.Equal(0x2500, Cell(bridge, 0, 1)); // SO → G1 graphics ─
        Assert.Equal('q', Cell(bridge, 0, 2));    // SI → G0 again
    }

    /// <summary>vttest item 54: DEC special graphics are REAL glyphs, not ASCII simulation.</summary>
    [Theory]
    [InlineData('q', 0x2500)] // ─ horizontal line
    [InlineData('x', 0x2502)] // │ vertical line
    [InlineData('l', 0x250C)] // ┌ top-left corner
    [InlineData('k', 0x2510)] // ┐ top-right corner
    [InlineData('m', 0x2514)] // └ bottom-left corner
    [InlineData('j', 0x2518)] // ┘ bottom-right corner
    [InlineData('n', 0x253C)] // ┼ crossing
    [InlineData('t', 0x251C)] // ├ left tee
    [InlineData('u', 0x2524)] // ┤ right tee
    [InlineData('w', 0x252C)] // ┬ top tee
    [InlineData('v', 0x2534)] // ┴ bottom tee
    [InlineData('`', 0x25C6)] // ◆ diamond
    [InlineData('a', 0x2592)] // ▒ checker board
    [InlineData('f', 0x00B0)] // ° degree
    [InlineData('g', 0x00B1)] // ± plus-minus
    [InlineData('}', 0x00A3)] // £ pound
    [InlineData('~', 0x00B7)] // · centered dot
    public void DecGraphics_MapsToRealUnicode(char input, int expected)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b(0" + input);
        Assert.Equal(expected, Cell(bridge, 0, 0));
    }

    /// <summary>Charset switch mid-line affects only subsequent cells (no retroactive rewrite).</summary>
    [Fact]
    public void CharsetSwitch_MidLine_OnlyAffectsNewCells()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "qq\x1b(0qq\x1b(Bqq");
        Assert.Equal('q', Cell(bridge, 0, 0));
        Assert.Equal('q', Cell(bridge, 0, 1));
        Assert.Equal(0x2500, Cell(bridge, 0, 2));
        Assert.Equal(0x2500, Cell(bridge, 0, 3));
        Assert.Equal('q', Cell(bridge, 0, 4));
        Assert.Equal('q', Cell(bridge, 0, 5));
    }

    /// <summary>Unhappy: unknown charset designator (ESC ( Z) must not crash; printing continues.</summary>
    [Fact]
    public void UnknownCharsetDesignator_NoCrash_PrintContinues()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b(Zabc");
        // Either fallback-to-default or ignored designation — cells must exist.
        Assert.Equal('a', Cell(bridge, 0, 0));
        Assert.Equal('c', Cell(bridge, 0, 2));
    }

    /// <summary>
    /// Vendor regression (vttest menu 3): DEC supplemental designators '1'
    /// (alternate ROM standard graphics) and '2' (special graphics) must be
    /// registered — vttest sends ESC (1 / ESC )2 and the parser logged
    /// "Unknown ESC code" before the fix.
    /// </summary>
    [Theory]
    [InlineData('1')]
    [InlineData('2')]
    public void DecSupplementalDesignators_MapToGraphics(char designator)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b(" + designator + "q");
        Assert.Equal(0x2500, Cell(bridge, 0, 0)); // ─
    }
}
