using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T8 regression: vttest menu-1 item 3 (autowrap mixing control/print
/// chars) exposed a DECCOLM bug — the 132→80 switch reflowed the E-fill screen
/// into scrollback instead of clearing it (DEC spec: DECCOLM erases + homes).
/// Vendor fix: Terminal.Reset() now clears the buffer and homes the cursor.
/// Replicates the exact wire sequence captured from the rig.
/// </summary>
public sealed class DeccolmClearRegressionTests
{
    /// <summary>Feeds raw text under the lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Item-3 wire sequence: header stays at top, letters land in the margins.</summary>
    [Fact]
    public void Deccolm132To80_ClearsScreen_HeaderAtTop()
    {
        using var bridge = new TerminalBridge();
        // Startup + item 1 (80-col frame) abbreviated: DECALN + some text.
        Feed(bridge, "\x1b[?40h\x1b[2J\x1b[?3l\x1b#8\x1b[9;10Hframe text Push <RETURN>");
        // Item 2: switch to 132, DECALN, frame, pause.
        Feed(bridge, "\x1b[?3h\x1b#8\x1b[9;36H132 frame Push <RETURN>");
        // Item 3 start: back to 80, header printed at cursor via LF.
        Feed(bridge, "\x1b[?3l\x1b[?3lTest of autowrap, mixing control and print characters.\nThe left/right margins should have letters in order:\n");
        // Region + origin mode, then the A/a pair. CUP 19;1 → relative row 18
        // → absolute ScrollTop+18 = 20; the trailing LF at ScrollBottom scrolls
        // the region, moving the A/a row up to 19.
        Feed(bridge, "\x1b[3;21r\x1b[?6h\x1b[19;1HA\x1b[19;80Ha\n");

        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(80, t.Cols);
            // DECCOLM cleared scrollback: buffer holds exactly the viewport.
            Assert.Equal(0, t.Buffer.YBase);
            Assert.Equal(t.Rows, t.Buffer.Lines.Length);
            // Header must be intact on rows 0/1 (not scrolled into history).
            var row0 = t.Buffer.Lines[0].TranslateToString(true).ToString() ?? "";
            Assert.Contains("Test of autowrap", row0);
            Assert.Equal('A', (char)t.Buffer.Lines[19][0].Code);
            Assert.Equal('a', (char)t.Buffer.Lines[19][79].Code);
        }
    }

    /// <summary>RIS (ESC c) also clears the screen and scrollback (same Reset path).</summary>
    [Fact]
    public void Ris_ClearsScreenAndScrollback()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i}\r\n")));
        // NOTE: "\x1bc" would parse as greedy hex escape U+01BC — concatenate.
        Feed(bridge, "\x1b" + "c");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(0, t.Buffer.YBase);
            Assert.Equal(t.Rows, t.Buffer.Lines.Length);
            Assert.Equal(0, t.Buffer.X);
            Assert.Equal(0, t.Buffer.Y);
        }
    }
}
