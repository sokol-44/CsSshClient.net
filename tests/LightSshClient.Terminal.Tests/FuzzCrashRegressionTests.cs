using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.7: regression for libFuzzer crash artifact
/// tools/fuzz-findings/terminal/crash-eb196f11050bc97a1b558df1b7958a3370dd0fc0 —
/// DCH (CSI P) after a DECCOLM shrink ran DeleteCells with a cursor X beyond
/// the (shorter) line → IndexOutOfRangeException. Feed slicing replicates
/// TerminalTarget exactly (input-derived sizes) so the minimized reproducer
/// keeps its packet-boundary behavior. Contract: no exception, invariants hold.
/// </summary>
public sealed class FuzzCrashRegressionTests
{
    /// <summary>Replays the DCH crash artifact through the production feed path; must not throw.</summary>
    [Fact]
    public void CrashArtifact_DchAfterDeccolmShrink_NoCrash()
        => ReplayArtifact("crash-eb196f11050bc97a1b558df1b7958a3370dd0fc0");

    /// <summary>Replays the Print spacer-fit crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_PrintSpacerFit_NoCrash()
        => ReplayArtifact("crash-1423cf8f551e0ceed9c3ac3353a8939b6ca96737");

    /// <summary>Synthetic Print trigger covering the spacer loop and negative-X path.</summary>
    [Fact]
    public void Print_SpacerFit_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[?3h");        // 132 cols
            Feed(t, "\x1b" + "[1;132H");     // park X far right
            Feed(t, "\x1b" + "[?3l");        // shrink to 80
            Feed(t, "\x1b" + "[1;132H");     // hostile stale X again
            Feed(t, "漢字");                  // wide glyphs + spacer loop guard
            Feed(t, "\x1b" + "[4h");         // insert mode
            Feed(t, "\x1b" + "[1;132H");
            Feed(t, "ab");
            Assert.InRange(t.Buffer.X, 0, t.Cols);
        }
    }

    /// <summary>Replays the Print stale-cursor crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_PrintStaleCursorAfterShrink_NoCrash()
        => ReplayArtifact("crash-47430505703dbcf2b2c21725a306c339c9222bea");

    /// <summary>Replays the REP after-cursor-mutation crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_RepAfterCursorMutation_NoCrash()
        => ReplayArtifact("crash-4808a807b516aafb0e14caeb177470a0c78e2847");

    /// <summary>Replays the reflow Resize ArgumentException crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_ReflowNarrowerSourceArray_NoCrash()
        => ReplayArtifact("crash-a96495fe496f411943fd011ef5456177aec987a4");

    /// <summary>Replays the ECH ReplaceCells crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_EraseCharsReplaceCells_NoCrash()
        => ReplayArtifact("crash-fa92132a4f3825abfc6e7c18457efdbdf5daf115");

    /// <summary>Replays the Print NullReferenceException crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_PrintNullReference_NoCrash()
        => ReplayArtifact("crash-a0e136dbac28065a2020602c5d8d24eb113db26e");

    /// <summary>Replays the Tab NextTabStop crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_NextTabStop_NoCrash()
        => ReplayArtifact("crash-4e2ccd3bc93f798535b711c9c93145a4600efe5c");

    /// <summary>Replays the REP line-write crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_RepWrite_NoCrash()
        => ReplayArtifact("crash-03e8c9879d6cf00212d4c3a124a7d54b38a8030a");

    /// <summary>Replays the ED1 last-row crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_Ed1LastRow_NoCrash()
        => ReplayArtifact("crash-8025eb2c88559f72a406f64acd5439729b2f9d35");

    /// <summary>Synthetic ED1 trigger: cursor on the last row at/past the right edge,
    /// then CSI 1J — the next-line unwrap must not index past the grid.</summary>
    [Fact]
    public void Ed1_CursorOnLastRow_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[24;80H");   // last row, last column
            Feed(t, "\x1b" + "[1J");       // erase above (next-line unwrap path)
            Feed(t, "\x1b" + "[24;81H");   // pending-wrap X == Cols
            Feed(t, "\x1b" + "[1J");
            Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
        }
    }

    /// <summary>Synthetic Print trigger: stale X past the row after DECCOLM shrink,
    /// in both wrap and no-wrap modes, plus insert mode and a wide glyph.</summary>
    [Fact]
    public void Print_StaleCursorAfterShrink_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[?3h");        // 132 cols
            Feed(t, "\x1b" + "[1;132H");     // park X far right
            Feed(t, "\x1b" + "[?3l");        // shrink to 80
            Feed(t, "\x1b" + "[1;132H");     // hostile stale X again
            Feed(t, "abc");                  // wrap-mode print must clamp
            Feed(t, "\x1b" + "[?7l");        // wrap off
            Feed(t, "\x1b" + "[1;132H");
            Feed(t, "xyz");                  // no-wrap print must clamp
            Feed(t, "\x1b" + "[4h");         // insert mode
            Feed(t, "\x1b" + "[1;132H");
            Feed(t, "漢");                   // wide glyph + spacer guard
            Assert.InRange(t.Buffer.X, 0, t.Cols);
        }
    }

    /// <summary>Synthetic minimal trigger: park X near column 131, shrink to 80, then DCH.</summary>
    [Fact]
    public void Dch_AfterColumnShrink_StaleCursor_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[?3h");          // DECCOLM 132
            Feed(t, "\x1b" + "[1;132H");       // cursor to the far right
            Feed(t, "\x1b" + "[?3l");          // shrink to 80 (stale X survives in hostile orderings)
            Feed(t, "\x1b" + "[2J\x1b[H");     // reset visible state
            Feed(t, "\x1b" + "[1;132H");       // hostile: X beyond the row again
            Feed(t, "\x1b" + "[5P");           // DCH must clamp, not index out of bounds
            Feed(t, "\x1b" + "[5'~");          // DECDC sibling path
            Feed(t, "\x1b" + "[5'}");          // DECIC sibling path
            Assert.InRange(t.Buffer.X, 0, t.Cols);
        }
    }

    /// <summary>Regression for libFuzzer artifact crash-ab3f66a4… — DECRQCRA in origin mode
    /// with margins: clamps ran BEFORE the origin offset, and rect.valid was ignored →
    /// out-of-bounds / null line walk. Both must be safe now.</summary>
    [Fact]
    public void Decrqcra_OriginModeWithMargins_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[10;20r");        // scroll region
            Feed(t, "\x1b" + "[?6h");           // origin mode
            Feed(t, "\x1b" + "[?69h");          // margin mode
            Feed(t, "\x1b" + "[10;70s");        // DECSLRM left/right
            Feed(t, "\x1b" + "[1;1;1;99;99*y"); // DECRQCRA beyond the grid
            Feed(t, "\x1b" + "[1;1;99;1;1*y");  // inverted rectangle (valid=false)
            Feed(t, "\x1b" + "[1;1;2;3;4;1;1;1;1$v"); // DECCRA same helper
        }
    }

    /// <summary>Replays the Backspace left-of-margin X-floor crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_BackspaceXFloor_NoCrash()
        => ReplayArtifact("crash-97a7689416ed4491d95efb7ee428bf7b4e84f23d");

    /// <summary>Replays the MatchColor NotImplementedException truecolor crash artifact; must not throw.</summary>
    [Fact]
    public void CrashArtifact_MatchColorTruecolor_NoCrash()
        => ReplayArtifact("crash-69b76b438138ad0558264fb3614054800860c049");

    /// <summary>Synthetic interrupted-CSI truecolor input minimized from crash-2e7d8ff... (19 B):
    /// SGR 38;2 aborted by a second CSI must not throw (MatchColor fixed in 0.1.24).</summary>
    [Fact]
    public void SgrTruecolorInterrupted_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[38;2" + "\x1b" + "[38;2;;9;;9m");
            Assert.InRange(t.Buffer.X, 0, t.Cols);
            Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
        }
    }

    /// <summary>Synthetic REP trigger minimized from crash-ee53a748... (624 B): hostile right
    /// margin beyond the grid, wide glyph in the last cell, then REP — the wide-glyph spacer
    /// write must not index past the row (0.1.27 T3).</summary>
    [Fact]
    public void Rep_WideGlyphSpacerPastRowEnd_NoCrash()
    {
        using var bridge = new TerminalBridge();
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Feed(t, "\x1b" + "[?69h");      // DECLRMM: margin mode
            Feed(t, "\x1b" + "[1;200s");    // DECSLRM: right margin beyond the 80-col grid
            Feed(t, "\x1b" + "[1;79H");     // wide glyph at column 78 (0-based)
            Feed(t, "漢");
            Feed(t, "\x1b" + "[1;81H");     // hostile X -> last column (79)
            Feed(t, "\x1b" + "[?2096b");    // REP: spacer write at row end must not throw
            Assert.InRange(t.Buffer.X, 0, t.Cols);
            Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
        }
    }

    /// <summary>Locates a committed crash artifact relative to the test binary.</summary>
    private static byte[] FindArtifact(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "tools", "fuzz-findings", "terminal", name);
            if (File.Exists(candidate))
            {
                return File.ReadAllBytes(candidate);
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("fuzz crash artifact missing from repo (tools/fuzz-findings/terminal).");
    }

    /// <summary>Feeds an artifact with TerminalTarget's input-derived slicing; asserts invariants.</summary>
    private static void ReplayArtifact(string name)
    {
        var artifact = FindArtifact(name);
        using var bridge = new TerminalBridge();
        bridge.Attach(new NullSink());

        // Same slicing rule as tools/LightSshClient.Fuzz/Targets/TerminalTarget.cs.
        var offset = 0;
        var i = 0;
        while (offset < artifact.Length)
        {
            var sliceLen = Math.Min(1 + (artifact[i++ % artifact.Length] % 512), artifact.Length - offset);
            lock (bridge.AcquireLock())
            {
                bridge.Terminal.Feed(artifact.AsSpan(offset, sliceLen).ToArray(), sliceLen);
            }
            offset += sliceLen;
        }

        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.InRange(t.Buffer.X, 0, t.Cols);
            Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
        }
    }

    /// <summary>Feeds a string as UTF-8 bytes (caller holds the lock).</summary>
    private static void Feed(XtermSharp.Terminal t, string s)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(s);
        t.Feed(bytes, bytes.Length);
    }

    /// <summary>No-op session: engine replies are discarded (crash test only).</summary>
    private sealed class NullSink : ISshSession
    {
        /// <inheritdoc/>
        public bool IsConnected => true;
        /// <inheritdoc/>
        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        /// <inheritdoc/>
        public event Action<string>? Disconnected { add { } remove { } }
        /// <inheritdoc/>
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        /// <inheritdoc/>
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        /// <inheritdoc/>
        public Task ConnectAsync(SessionProfile p, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        /// <inheritdoc/>
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default) => ValueTask.CompletedTask;
        /// <inheritdoc/>
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        /// <inheritdoc/>
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}