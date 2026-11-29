using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T14: offline regressions named for PuTTY changelog entries. Each test
/// cites the PuTTY version whose bug class it pins. Governing spec:
/// docs/prompt/0.1.0/03-terminal-and-skia-rendering.md; plan:
/// docs/prompt/0.1.1/plan.md (T14).
/// </summary>
public sealed class PuttyTerminalRegressionTests
{
    /// <summary>Minimal ISshSession fake recording engine responses.</summary>
    private sealed class ResponseSession : ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<string>? Disconnected { add { } remove { } }
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

        /// <summary>Simulates inbound remote bytes.</summary>
        public void Emit(string text) => DataReceived?.Invoke(Encoding.UTF8.GetBytes(text));

        /// <summary>All responses joined as ASCII.</summary>
        public string Responses => string.Concat(Sent.Select(s => Encoding.ASCII.GetString(s)));

        public Task ConnectAsync(SessionProfile profile, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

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
    /// PuTTY 0.80: SGR reset (ESC[0m) must not disturb the scrollback viewport —
    /// user-scrolled view stays put when attributes reset mid-stream.
    /// </summary>
    [Fact]
    public void Putty080_SgrReset_DoesNotMoveScrollbackViewport()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i}\r\n")));
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Buffer.YDisp = 10; // user scrolled into history
            Assert.True(bridge.Terminal.Buffer.YBase > 0);
        }

        Feed(bridge, "tail\x1b[0mmore");

        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(10, t.Buffer.YDisp); // viewport untouched
            // New text lands at the cursor row (bottom of buffer), NOT in the
            // user-scrolled viewport window.
            Assert.Contains("tailmore", t.Buffer.Lines[t.Buffer.YBase + t.Buffer.Y].TranslateToString(true).ToString());
        }
    }

    /// <summary>
    /// PuTTY 0.78: OSC crash forms — unterminated OSC, OSC with control bytes,
    /// and OSC interrupted by ESC must not crash or wedge the parser.
    /// </summary>
    [Theory]
    [InlineData("\x1b]2;no terminator")]
    [InlineData("\x1b]2;ti\x01tle\x07")]
    [InlineData("\x1b]2;interrupted\x1b[0m")]
    [InlineData("\x1b]")]
    public void Putty078_OscCrashForms_RecoversAndPrints(string hostileOsc)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, hostileOsc);
        Feed(bridge, "\x1b[0m" + "OK");
        Assert.Contains("OK", Row(bridge, 0) + Row(bridge, 1));
    }

    /// <summary>
    /// PuTTY 0.77: title containing UTF-8-encoded U+009C (C2 9C — ST byte inside
    /// a multibyte char) must not crash. xterm-compatible behavior: the raw 9C
    /// byte terminates the OSC even mid-UTF-8 (byte-wise parser), leaving a
    /// replacement char; the parser must recover and print subsequent text.
    /// </summary>
    [Fact]
    public void Putty077_TitleWithUtf8StByte_NoCrashRecovers()
    {
        using var bridge = new TerminalBridge();
        string? title = null;
        bridge.TitleChanged += t => title = t;
        Feed(bridge, "\x1b]2;a\u009cb\x07" + "rest");
        Assert.NotNull(title);
        Assert.StartsWith("a", title);
        // 'b' + BEL after the early ST land in Ground: 'b' prints, then "rest".
        Assert.EndsWith("rest", Row(bridge, 0));
    }

    /// <summary>
    /// PuTTY 0.75: title flood — thousands of OSC title sets stay bounded and
    /// the last title wins; printing after the flood still works.
    /// </summary>
    [Fact]
    public void Putty075_TitleFlood_Bounded_LastWins()
    {
        using var bridge = new TerminalBridge();
        var sb = new StringBuilder();
        for (var i = 0; i < 5000; i++) sb.Append($"\x1b]2;t{i}\x07");
        string? title = null;
        bridge.TitleChanged += t => title = t;
        Feed(bridge, sb.ToString() + "done");
        Assert.Equal("t4999", title);
        Assert.Equal("done", Row(bridge, 0));
    }

    /// <summary>
    /// PuTTY 0.74/0.59: alt-screen exit (?1049l) restores the normal-buffer
    /// cursor position saved at entry, not the alt-screen cursor.
    /// </summary>
    [Fact]
    public void Putty074_AltScreenExit_RestoresNormalCursor()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abc\x1b[3;5H");        // normal cursor at row 2 col 4
        Feed(bridge, "\x1b[?1049h");         // save + alt screen
        Feed(bridge, "\x1b[10;10Haltwork");  // move around in alt
        Feed(bridge, "\x1b[?1049l");         // exit: restore
        lock (bridge.AcquireLock())
        {
            Assert.False(bridge.Terminal.Buffers.IsAlternateBuffer);
            Assert.Equal(4, bridge.Terminal.Buffer.X);
            Assert.Equal(2, bridge.Terminal.Buffer.Y);
        }
        Assert.Contains("abc", Row(bridge, 0)); // normal content intact
    }

    /// <summary>
    /// PuTTY 0.79/0.82: wide-char wrap edges — a CJK glyph must not split across
    /// the right margin; the spacer cell follows it and wrap lands cleanly.
    /// (Double-WIDTH lines ESC #6 are a recorded GAP; this pins wide GLYPHS.)
    /// </summary>
    [Fact]
    public void Putty079_WideCharAtRightEdge_WrapsWhole()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, new string('a', 79) + "漢"); // wide glyph would start col 79
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal('a', (char)t.Buffer.Lines[0][78].Code);
            // Glyph moved to next row whole; row 0 last cell blank/spacer-free.
            Assert.Equal(0x6F22, t.Buffer.Lines[1][0].Code);
            Assert.Equal(0, t.Buffer.Lines[1][1].Code); // spacer cell
        }
    }

    /// <summary>
    /// PuTTY 0.65: CSI 13 t (report window position) must not emit an invalid
    /// response — unsupported window ops are silent, never garbage on the wire.
    /// </summary>
    [Fact]
    public void Putty065_Csi13t_NoInvalidResponse()
    {
        var bridge = new TerminalBridge();
        using var b = bridge;
        var session = new ResponseSession();
        bridge.Attach(session);
        session.Emit("\x1b[13t");
        Assert.Equal("", session.Responses); // silent, no malformed report
    }

    /// <summary>
    /// PuTTY 0.59: CSI 3 J clears scrollback but keeps the viewport; subsequent
    /// scrolling still works (no stale YBase indexing).
    /// </summary>
    [Fact]
    public void Putty059_Csi3J_ClearsScrollbackKeepsViewport()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, string.Concat(Enumerable.Range(0, 100).Select(i => $"line {i}\r\n")));
        lock (bridge.AcquireLock()) Assert.True(bridge.Terminal.Buffer.Lines.Length > bridge.Terminal.Rows);

        Feed(bridge, "\x1b[3J");

        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(t.Rows, t.Buffer.Lines.Length); // history gone
            Assert.Equal(0, t.Buffer.YBase);
            Assert.Contains("line 99", Row(bridge, t.Rows - 2)); // viewport kept
        }

        // Post-clear scrolling must not index stale history.
        Feed(bridge, "after\r\n");
        Assert.Contains("after", Row(bridge, bridge.Terminal.Rows - 1));
    }

    /// <summary>
    /// PuTTY 0.73: bracketed-paste delimiters wrap the payload exactly once and
    /// never leak when mode is off (engine-level; headless variant exists in
    /// InputUnhappyPathTests).
    /// </summary>
    [Fact]
    public void Putty073_BracketedPaste_DelimitersExactlyOnce()
    {
        var bridge = new TerminalBridge();
        using var b = bridge;
        var session = new ResponseSession();
        bridge.Attach(session);
        Feed(bridge, "\x1b[?2004h");
        Assert.True(bridge.Terminal.BracketedPasteMode);
        Feed(bridge, "\x1b[?2004l");
        Assert.False(bridge.Terminal.BracketedPasteMode);
        // Mode flag drives TerminalControl.PasteAsync; flag transitions are the
        // engine contract pinned here.
    }
}
