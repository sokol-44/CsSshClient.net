using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T4: hostile/malformed parser input — truncated and oversized CSI/OSC/DCS,
/// out-of-range parameters, C1 controls. Contract: no exception, no hang, and the
/// parser recovers (a following valid CSI 6n DSR still round-trips). Includes the
/// PuTTY 0.66 vuln-ech-overflow regression class (huge ECH parameter).
/// Governing spec: docs/prompt/0.1.0/03-terminal-and-skia-rendering.md.
/// </summary>
public sealed class ParserRobustnessTests
{
    /// <summary>Minimal ISshSession fake capturing engine responses (DSR reports).</summary>
    private sealed class ResponseSink : ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<string>? Disconnected { add { } remove { } }
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        public Task ConnectAsync(SessionProfile profile, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Feeds raw bytes through a bare bridge under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Creates a bridge attached to a response sink (engine DSR/DA replies).</summary>
    private static TerminalBridge NewBridge(out ResponseSink sink)
    {
        var bridge = new TerminalBridge();
        sink = new ResponseSink();
        bridge.Attach(sink);
        return bridge;
    }

    /// <summary>
    /// Recovery probe: after hostile input, a valid DSR must still produce a
    /// cursor-position report — proves the state machine returned to Ground.
    /// </summary>
    private static void AssertParserRecovers(TerminalBridge bridge, ResponseSink sink)
    {
        sink.Sent.Clear();
        Feed(bridge, "\x1b[6n");
        var response = Encoding.ASCII.GetString(Assert.Single(sink.Sent));
        Assert.Matches(@"^\x1b\[\d+;\d+R$", response);
    }

    /// <summary>Unhappy: CSI without final byte, then garbage, then valid text — no crash, recovers.</summary>
    [Fact]
    public void TruncatedCsi_ThenGarbage_Recovers()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[38;2;"); // truncated SGR, no final byte
        Feed(bridge, "\x1b[");      // another truncated introducer
        Feed(bridge, "ok");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: oversized parameter count (>16) and huge values clamp without throwing.</summary>
    [Fact]
    public void OversizedCsiParams_Clamp_NoThrow()
    {
        using var bridge = NewBridge(out var sink);
        // 40 parameters, values up to int-scale; CUP must clamp into the grid.
        Feed(bridge, "\x1b[" + string.Join(";", Enumerable.Repeat("99999", 40)) + "H");
        lock (bridge.AcquireLock())
        {
            Assert.InRange(bridge.Terminal.Buffer.X, 0, bridge.Terminal.Cols);
            Assert.InRange(bridge.Terminal.Buffer.Y, 0, bridge.Terminal.Rows - 1);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: private-marker soup and unknown finals are ignored, parser recovers.</summary>
    [Fact]
    public void UnknownCsiFinals_AndMarkerSoup_Ignored()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[?1;2;3$#@@z\x1b[>0;0;0c\x1b[!p\x1b[0m");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: ECH with huge count erases at most the row (PuTTY 0.66 vuln-ech-overflow class).</summary>
    [Fact]
    public void EchHugeCount_ClampedToRow()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, new string('x', 80));
        Feed(bridge, "\x1b[1G\x1b[2147483647X"); // ECH int.MaxValue from col 1
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            // Whole row erased, but no out-of-bounds write / crash.
            Assert.Equal(0, line.GetTrimmedLength());
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: CUU/CUD/CUF/CUB with extreme counts clamp at grid edges.</summary>
    [Fact]
    public void CursorMovement_ExtremeCounts_Clamp()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[99999A\x1b[99999B\x1b[99999C\x1b[99999D");
        lock (bridge.AcquireLock())
        {
            Assert.InRange(bridge.Terminal.Buffer.X, 0, bridge.Terminal.Cols);
            Assert.InRange(bridge.Terminal.Buffer.Y, 0, bridge.Terminal.Rows - 1);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: inverted DECSTBM region must not corrupt scrolling.</summary>
    [Fact]
    public void InvertedScrollRegion_NoCorruption()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[20;5r"); // top > bottom — invalid region
        Feed(bridge, string.Concat(Enumerable.Repeat("line\r\n", 40)));
        lock (bridge.AcquireLock())
        {
            Assert.InRange(bridge.Terminal.Buffer.Y, 0, bridge.Terminal.Rows - 1);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: IL/DL beyond the region clamp; buffer line count stays bounded.</summary>
    [Fact]
    public void InsertDeleteLines_BeyondRegion_Bounded()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[5;10r\x1b[6H\x1b[9999L\x1b[9999M");
        lock (bridge.AcquireLock())
        {
            var lines = bridge.Terminal.Buffer.Lines;
            Assert.True(lines.Length <= bridge.Terminal.Rows + 5000); // scrollback cap respected
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: unterminated OSC followed by valid output — parser recovers via next ESC.</summary>
    [Fact]
    public void UnterminatedOsc_Recovers()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b]2;title without terminator");
        Feed(bridge, "\x1b[0mvisible");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: huge OSC title (64 KB) is bounded — no OOM/hang, recovers.</summary>
    [Fact]
    public void HugeOscTitle_Bounded()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b]2;" + new string('T', 65536) + "\x07");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: OSC containing ST-lookalike bytes (0x9C in UTF-8 payload) terminates safely.</summary>
    [Fact]
    public void Osc_With0x9cPayload_NoCrash()
    {
        using var bridge = NewBridge(out var sink);
        // U+019C encodes as C6 9C — the 0x9C byte must not confuse the UTF-8 path.
        Feed(bridge, "\x1b]2;ƜƜƜ\x07after");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: unterminated DCS $q and garbage DCS payload — recovers after ST.</summary>
    [Fact]
    public void UnterminatedDcs_ThenSt_Recovers()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1bP$q\"p");        // DECRQSS without ST
        Feed(bridge, "\x1b\\");            // ST closes it
        Feed(bridge, "\x1bPgarbage\x1b\\");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (crash-83c867f9): CAN (0x18) inside DCS passthrough
    /// MUST abort the sequence (DEC "anywhere" rule). The vendored EXECUTABLES
    /// range wrongly included 0x18, so DcsPut swallowed CAN as payload and the
    /// DECRQSS handler stayed armed — the next request replayed a stale reply.
    /// Contract: CAN discards the pending DCS silently; the FOLLOWING valid
    /// DECRQSS produces exactly ONE DECRPSS reply.
    /// </summary>
    [Fact]
    public void CanInsideDcs_Aborts_NoStaleReplay()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1bP$qm");          // DECRQSS SGR request, unterminated
        Feed(bridge, "\x18");              // CAN: abort, no reply expected
        Assert.Empty(sink.Sent);
        Feed(bridge, "\x1bP$qm\x1b\\");    // fresh request, properly terminated
        var replies = string.Concat(sink.Sent.Select(s => Encoding.ASCII.GetString(s)));
        // Exactly one DECRPSS (1$r...$r), not two.
        Assert.Equal(1, CountOccurrences(replies, "$r"));
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding companion: SUB (0x1a) aborts a pending DCS the same
    /// way CAN does; a later valid request answers exactly once.
    /// </summary>
    [Fact]
    public void SubInsideDcs_Aborts_NoStaleReplay()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1bP$qm");
        Feed(bridge, "\x1a");              // SUB: abort
        Assert.Empty(sink.Sent);
        Feed(bridge, "\x1bP$qm\x1b\\");
        var replies = string.Concat(sink.Sent.Select(s => Encoding.ASCII.GetString(s)));
        Assert.Equal(1, CountOccurrences(replies, "$r"));
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Counts non-overlapping occurrences of a marker in text.</summary>
    private static int CountOccurrences(string text, string marker)
    {
        var count = 0;
        var idx = 0;
        while ((idx = text.IndexOf(marker, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += marker.Length;
        }
        return count;
    }

    /// <summary>
    /// 0.1.5 fuzz finding (crash-a90b27f3): truncated SGR extended-color
    /// sequences must not throw IndexOutOfRangeException — "CSI 38 m",
    /// "CSI 38;2;1;14 m", "CSI 48;5 m" all index past pars upstream.
    /// Contract: no exception, attributes before the tail still apply,
    /// parser recovers.
    /// </summary>
    [Theory]
    [InlineData("\x1b[38m")]
    [InlineData("\x1b[48m")]
    [InlineData("\x1b[38;2m")]
    [InlineData("\x1b[38;2;1m")]
    [InlineData("\x1b[38;2;1;14m")]
    [InlineData("\x1b[48;2;1;14m")]
    [InlineData("\x1b[38;5m")]
    [InlineData("\x1b[48;5m")]
    [InlineData("\x1b[1;38;2;9m")]
    public void TruncatedSgrExtendedColor_NoThrow(string sequence)
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, sequence + "text");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (slow-unit-2dbbd3e9): SU/SD with a huge count
    /// (CSI 10491049 S) looped per line — 5.7 s for 33 bytes (DoS hang).
    /// Clamped to the scroll-region height: full-region scroll is the
    /// semantic ceiling. Contract: completes fast, rows blank, recovers.
    /// </summary>
    [Theory]
    [InlineData('S')]
    [InlineData('T')]
    public void HugeScrollCount_Clamped_Fast(char final)
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "a\r\nb\r\nc");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, $"\x1b[10491049{final}");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"SU/SD huge count hang: {sw.ElapsedMilliseconds} ms");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (timeout-b67f6ce6): IL/DL with a huge count
    /// (CSI 333333333 L) spliced lines unboundedly — 24 s for 53 bytes.
    /// Clamped to the rows between cursor and scroll bottom (inserting or
    /// deleting more just blanks them all). Contract: fast, recovers.
    /// </summary>
    [Theory]
    [InlineData('L')]
    [InlineData('M')]
    public void HugeLineCount_Clamped_Fast(char final)
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "a\r\nb\r\nc");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, $"\x1b[333333333{final}");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"IL/DL huge count hang: {sw.ElapsedMilliseconds} ms");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding companion: REP with wrap disabled pins the cursor
    /// at the right margin; upstream spun the full count overwriting one
    /// cell. Now breaks after the first overflow — huge counts stay fast.
    /// </summary>
    [Fact]
    public void RepHugeCount_WrapOff_Fast()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[?7l");          // DECAWM off
        Feed(bridge, new string('x', 80)); // fill row to the margin
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, "\x1b[2000000000b");  // REP 2e9
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"REP wrap-off hang: {sw.ElapsedMilliseconds} ms");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (slow-unit-86493672): REP with wrap ON wrote ~1e8
    /// cells plus a scroll per row from a hostile CSI 880260040 b (3.6 s for
    /// 39 bytes). Clamped to one screenful of cells — visible state converges
    /// after a region of repeats; extra iterations only churn scrollback.
    /// </summary>
    [Fact]
    public void RepHugeCount_WrapOn_Fast()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "x");                 // preceding glyph, wrap ON (default)
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, "\x1b[880260040b");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"REP wrap-on hang: {sw.ElapsedMilliseconds} ms");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (crash-2533eefc): CSI 20/21 t (report icon/window
    /// title) dereferenced Title/IconTitle before any OSC set them — null
    /// initial state threw NullReferenceException. Contract: empty-title
    /// report (OSC l ST), no exception, parser recovers.
    /// </summary>
    [Theory]
    [InlineData("\x1b[20t")]
    [InlineData("\x1b[21t")]
    public void ReportTitle_BeforeAnyOsc_NoThrow(string sequence)
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, sequence);
        var reply = Encoding.ASCII.GetString(Assert.Single(sink.Sent));
        Assert.Equal("\x1b]l\x1b\\", reply); // empty title report
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (timeout-fb15e58f): CHT/CBT with a huge count
    /// (CSI 9999999999082953610 I) spun the tab loop ~2e9 times — NextTabStop
    /// pins at the margin after at most Cols stops. Clamped to Cols.
    /// Contract: fast, cursor at margin, parser recovers.
    /// </summary>
    [Theory]
    [InlineData('I')]
    [InlineData('Z')]
    public void HugeTabCount_Clamped_Fast(char final)
    {
        using var bridge = NewBridge(out var sink);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, $"\x1b[2000000000{final}");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"CHT/CBT huge count hang: {sw.ElapsedMilliseconds} ms");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.5 fuzz finding (crash-240d56b7): RI (ESC M) with the cursor ABOVE
    /// a non-zero scroll region (DECSTBM homes to 0,0 which can be &lt; top)
    /// decremented Y to -1 → Lines[-1] on the next Print. Guarded Y &gt; 0
    /// (xterm.js parity). Contract: cursor stays in bounds, text prints.
    /// </summary>
    [Fact]
    public void ReverseIndex_AboveScrollRegion_StaysInBounds()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "\x1b[20;24r");   // region rows 20–24; cursor homes to row 1
        Feed(bridge, "\x1bM");         // RI at row 0, above the region
        Feed(bridge, "\x1bM");         // again — must not go negative
        Feed(bridge, "ok");
        lock (bridge.AcquireLock())
        {
            Assert.InRange(bridge.Terminal.Buffer.Y, 0, bridge.Terminal.Rows - 1);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: C1 controls (0x84 IND / 0x85 NEL / 0x88 HTS) execute without crashing.</summary>
    [Fact]
    public void C1Controls_Execute_NoCrash()
    {
        using var bridge = NewBridge(out var sink);
        var bytes = new byte[] { 0x84, 0x85, 0x88, (byte)'a', (byte)'\r', (byte)'\n' };
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>Unhappy: REP with huge count after a glyph stays bounded (no unbounded loop).</summary>
    [Fact]
    public void RepHugeCount_Bounded()
    {
        using var bridge = NewBridge(out var sink);
        Feed(bridge, "z\x1b[999999b");
        lock (bridge.AcquireLock())
        {
            Assert.InRange(bridge.Terminal.Buffer.X, 0, bridge.Terminal.Cols);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// Unhappy: NUL bytes are ignored mid-text. Known engine quirk (documented,
    /// not fixed): the Ground print fast path treats every byte &gt; 0x1F as
    /// printable, so DEL (0x7F) is decoded as U+007F instead of being ignored;
    /// NUL inside a print run can also be swallowed into the UTF-8 decoder.
    /// Contract asserted here: no crash, parser recovers, NUL between controls ignored.
    /// </summary>
    [Fact]
    public void NulAndDel_NoCrash_Recovers()
    {
        using var bridge = NewBridge(out var sink);
        // NUL between two control chars hits the transition table (ignored).
        var bytes = new byte[] { (byte)'\r', 0x00, (byte)'\n', (byte)'a', (byte)'b' };
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
        // Hostile DEL run must not throw or hang.
        Feed(bridge, "\x7f\x7f\x7f");
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.1 T17 (rig urandom-fuzz flake): engine diagnostics are opt-in.
    /// Hostile fallback floods (unknown EXECUTE/CSI codes) must NOT write to
    /// the console by default — synchronous console writes under the parser
    /// lock stalled the feed loop past 30 s. With EnableLogging the messages
    /// still appear (debuggability preserved).
    /// </summary>
    [Fact]
    public void HostileFallbackFlood_LoggingOffByDefault_NoConsoleWrites()
    {
        // 2000 unknown EXECUTE codes (0x01 is not a registered control).
        var hostile = Enumerable.Repeat((byte)0x01, 2000).ToArray();

        var original = Console.Out;
        try
        {
            // Default options: silent — zero console output during the flood.
            var silent = new StringWriter();
            Console.SetOut(silent);
            using (var bridge = new TerminalBridge())
            {
                lock (bridge.AcquireLock()) bridge.Terminal.Feed(hostile, hostile.Length);
            }
            Assert.Equal(string.Empty, silent.ToString());

            // Opt-in: diagnostics reappear for debugging sessions.
            var loud = new StringWriter();
            Console.SetOut(loud);
            using (var bridge = new TerminalBridge(new XtermSharp.TerminalOptions { EnableLogging = true }))
            {
                lock (bridge.AcquireLock()) bridge.Terminal.Feed(hostile, hostile.Length);
            }
            Assert.Contains("Unknown EXECUTE code", loud.ToString());
        }
        finally
        {
            // Restore the runner's console even if an assertion throws.
            Console.SetOut(original);
        }
    }

    /// <summary>
    /// 0.1.1 T17 (rig urandom-fuzz flake), UTF-8-mode C1 semantics: raw bytes
    /// 0x80-0x9f are NEVER C1 controls (xterm.js parses decoded codepoints) —
    /// they are UTF-8 payload or replacement chars. APC strings open only via
    /// ESC ^ and swallow high bytes until ESC \; a random-stream 0x98/0x9E/0x9F
    /// must NOT open a string that eats subsequent shell output.
    /// </summary>
    [Fact]
    public void C1StringStates_HighBytes_SwallowedUntilTerminator()
    {
        using var bridge = NewBridge(out var sink);
        // ESC ^ APC + high bytes + ESC \ ST, then visible text: only text prints.
        var bytes = new byte[] { 0x1b, 0x5e, 0xC3, 0xA9, 0xFF, 0xFE, 0x1b, 0x5c, (byte)'O', (byte)'K' };
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
        lock (bridge.AcquireLock())
        {
            var row = bridge.Terminal.Buffer.Lines[bridge.Terminal.Buffer.YBase].TranslateToString(true).ToString();
            Assert.StartsWith("OK", row);
        }
        AssertParserRecovers(bridge, sink);

        // Raw C1-range bytes in Ground are payload, not string introducers:
        // the marker after them must survive (rig FUZZ_OK regression).
        using var bridge2 = NewBridge(out var sink2);
        var bytes2 = new byte[] { 0x98, 0x9e, 0x9f, 0x9c, (byte)'O', (byte)'K' };
        lock (bridge2.AcquireLock()) bridge2.Terminal.Feed(bytes2, bytes2.Length);
        lock (bridge2.AcquireLock())
        {
            var buf = bridge2.Terminal.Buffer;
            var row = buf.Lines[buf.YBase + buf.Y].TranslateToString(true).ToString();
            Assert.EndsWith("OK", row);
            Assert.Equal(6, buf.X); // 4 payload cells + O + K
        }
        AssertParserRecovers(bridge2, sink2);
    }

    /// <summary>
    /// 0.1.1 T17 (rig urandom-fuzz marker corruption): a UTF-8 lead byte
    /// followed by a control char (0xC4 0x0D) must NOT swallow the control into
    /// a bogus U+FFFD — the CR/LF still execute and the following text starts
    /// at column 0 (minimal repro of the FUZZ_OK marker loss).
    /// </summary>
    [Fact]
    public void Utf8LeadFollowedByControl_ControlStillExecutes()
    {
        using var bridge = NewBridge(out var sink);
        var bytes = new byte[] { 0xD9, 0xFE, 0x9E, 0xC4, 0x0D, 0x0A,
            (byte)'F', (byte)'U', (byte)'Z', (byte)'Z', (byte)'_', (byte)'O', (byte)'K' };
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
        lock (bridge.AcquireLock())
        {
            var buf = bridge.Terminal.Buffer;
            var row = buf.Lines[buf.YBase + buf.Y].TranslateToString(true).ToString();
            // CR/LF executed → marker is on a fresh row, intact. The dangling
            // 0xC4 lead (print-run end) is put back like a split UTF-8 sequence
            // and joins the next print run as U+FFFD — cosmetic, no data loss.
            Assert.Contains("FUZZ_OK", row);
            var firstRow = buf.Lines[buf.YBase].TranslateToString(true).ToString();
            Assert.DoesNotContain("FUZZ_OK", firstRow);
        }
        AssertParserRecovers(bridge, sink);
    }

    /// <summary>
    /// 0.1.1 T17 (rig urandom-fuzz flake): OSC payload ending exactly at the
    /// feed-buffer boundary must not swallow the first byte of the next feed
    /// (OscPut scan read data[len], one past the slice). Simulates the bridge's
    /// 512-byte slicing with two consecutive Feed calls.
    /// </summary>
    [Fact]
    public void OscAtFeedBoundary_NextFeedFirstByte_NotSwallowed()
    {
        using var bridge = NewBridge(out var sink);
        // Feed 1 ends mid-OSC payload (no terminator yet).
        var first = Encoding.UTF8.GetBytes("X\x1b]0;title-payload");
        // Feed 2 starts with the OSC terminator, then marker text.
        var second = Encoding.UTF8.GetBytes("\x07MARKER");
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(first, first.Length);
            bridge.Terminal.Feed(second, second.Length);
        }
        lock (bridge.AcquireLock())
        {
            var row = bridge.Terminal.Buffer.Lines[bridge.Terminal.Buffer.YBase].TranslateToString(true).ToString();
            Assert.StartsWith("XMARKER", row);
        }
        AssertParserRecovers(bridge, sink);
    }
}
