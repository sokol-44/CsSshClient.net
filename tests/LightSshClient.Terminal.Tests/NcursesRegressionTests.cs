using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T13: regressions found while driving rig ncurses-examples
/// (tools/RigProbe ncurses-* scenarios). Vendor fixes: parameterless OSCs
/// (OSC 104 without ';') were logged as mal-formed; color-manipulation OSCs
/// (4/10–19/104–116, sent by ncurses on every exit) flooded the error log.
/// 0.1.7 update: OSC 4/10/11/12/104/110/111/112/52 are now IMPLEMENTED
/// (ColorOscTests/Osc52ClipboardTests); the text-flow contract asserted here
/// (color OSCs never disturb printing) still holds and is kept as a regression.
/// Remaining no-ops: 5/6/13–19/105/106/113–116.
/// </summary>
public sealed class NcursesRegressionTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>Trimmed row text.</summary>
    private static string Row(TerminalBridge bridge, int y)
    {
        lock (bridge.AcquireLock())
            return bridge.Terminal.Buffer.Lines[y].TranslateToString(true).ToString() ?? "";
    }

    /// <summary>
    /// Parameterless numeric OSC (ncurses sends OSC 104 BEL to reset colors on
    /// exit) must parse and be swallowed — printing after it continues.
    /// </summary>
    [Theory]
    [InlineData("104")]
    [InlineData("110")]
    [InlineData("112")]
    public void ParameterlessOsc_NumericId_Swallowed_PrintContinues(string id)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "before\x1b]" + id + "\x07" + "after");
        Assert.Equal("beforeafter", Row(bridge, 0));
    }

    /// <summary>Color-set OSCs with payload (OSC 4;1;rgb:..) apply color state but never disturb text flow.</summary>
    [Fact]
    public void ColorSetOsc_WithPayload_PrintContinues()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "x\x1b]4;1;rgb:ff/00/00\x1b\\y\x1b]10;rgb:00/ff/00\x07z");
        Assert.Equal("xyz", Row(bridge, 0));
    }

    /// <summary>Mal-formed OSC (non-numeric, no ';') still recovers — no crash, no stuck parser.</summary>
    [Fact]
    public void MalformedOsc_NonNumeric_Recovers()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]garbage\x07ok");
        Assert.Equal("ok", Row(bridge, 0));
    }

    /// <summary>OSC terminated by ST after color reset: identifier parse handles both terminators.</summary>
    [Fact]
    public void ParameterlessOsc_StTerminator_Swallowed()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]104\x1b\\done");
        Assert.Equal("done", Row(bridge, 0));
    }
}
