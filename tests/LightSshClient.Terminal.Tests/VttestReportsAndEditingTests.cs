using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T12: vttest score-card coverage for items not in T8–T10 — terminal
/// reports (78–84: LNM, DSR 5/6, DA1/DA2, DECRQSS), VT102 insert/delete
/// (89–92, 94–98, 100 at 80/132 engine-level), RIS/DECSTR (105). Keyboard
/// items (67–76) are covered by KeyMapperTests. Evidence map:
/// docs/prompt/0.1.1/vttest-scorecard.md.
/// </summary>
public sealed class VttestReportsAndEditingTests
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

    /// <summary>Creates a bridge wired to a response-recording session.</summary>
    private static (TerminalBridge Bridge, ResponseSession Session) Bundle()
    {
        var bridge = new TerminalBridge();
        var session = new ResponseSession();
        bridge.Attach(session);
        return (bridge, session);
    }

    /// <summary>Feeds text under the terminal lock.</summary>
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

    // ---- Reports (vttest menu 6) ----

    /// <summary>Item 80: DSR 5 answers CSI 0 n (terminal OK).</summary>
    [Fact]
    public void Dsr5_RespondsOk()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1b[5n");
        Assert.Equal("\x1b[0n", session.Responses);
    }

    /// <summary>Item 81: DSR 6 reports 1-based cursor position; origin mode subtracts ScrollTop.</summary>
    [Fact]
    public void Dsr6_ReportsCursorPosition_OriginRelative()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1b[7;21H\x1b[6n");
        Assert.Equal("\x1b[7;21R", session.Responses);

        // Origin mode: report is relative to the scroll region.
        session.Sent.Clear();
        session.Emit("\x1b[5;20r\x1b[?6h\x1b[3;4H\x1b[6n");
        Assert.Equal("\x1b[3;4R", session.Responses);
    }

    /// <summary>Item 82: primary DA (CSI c) answers VT100-with-AVO for TermName=xterm.</summary>
    [Fact]
    public void Da1_RespondsVt100Avo()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1b[c");
        Assert.Equal("\x1b[?1;2c", session.Responses);
    }

    /// <summary>Secondary DA (CSI > c) answers a VT510-class identification.</summary>
    [Fact]
    public void Da2_RespondsIdentification()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1b[>c");
        Assert.StartsWith("\x1b[>", session.Responses);
        Assert.EndsWith("c", session.Responses);
    }

    /// <summary>Items 83–84: DECRQSS reports DECSTBM margins and SGR state.</summary>
    [Fact]
    public void Decrqss_ReportsMarginsAndSgr()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1b[5;20r\x1bP$qr\x1b\\");
        Assert.Contains("5;20r", session.Responses);
        Assert.Contains("$r", session.Responses);

        session.Sent.Clear();
        session.Emit("\x1b[1;4m\x1bP$qm\x1b\\");
        Assert.Contains("1;4", session.Responses); // bold+underline reported
    }

    /// <summary>DECRQSS unhappy: unknown request → invalid response (DCS 0 $ r), no crash.</summary>
    [Fact]
    public void Decrqss_UnknownRequest_InvalidResponse()
    {
        var (bridge, session) = Bundle();
        using var b = bridge;
        session.Emit("\x1bP$qzz\x1b\\");
        Assert.Contains("0$r", session.Responses);
    }

    /// <summary>Items 78–79: LNM set (CSI 20 h) makes LF also CR; reset restores LF-only.</summary>
    [Fact]
    public void Lnm_SetAndReset_ControlsLfCr()
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        // Bridge default: ConvertEol=false (PTY owns EOL).
        Feed(bridge, "AB\nC");
        lock (bridge.AcquireLock()) Assert.Equal(3, bridge.Terminal.Buffer.X); // LF kept column

        Feed(bridge, "\x1b[20h\nD");
        lock (bridge.AcquireLock()) Assert.Equal(1, bridge.Terminal.Buffer.X); // LNM: LF→CR+LF

        Feed(bridge, "\x1b[20l\nE");
        lock (bridge.AcquireLock()) Assert.Equal(2, bridge.Terminal.Buffer.X); // reset: LF only
    }

    // ---- VT102 insert/delete (menu 8) ----

    /// <summary>Items 89/95: IL/DL shift lines within the scroll region at 80 and 132 cols.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(132)]
    public void InsertDeleteLines_WithinRegion(int cols)
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        if (cols == 132) Feed(bridge, "\x1b[?40h\x1b[?3h");
        Feed(bridge, "line0\r\nline1\r\nline2\r\nline3");
        Feed(bridge, "\x1b[2;1H\x1b[1L"); // insert 1 line at row 1
        Assert.Equal("line0", Row(bridge, 0));
        Assert.Equal("", Row(bridge, 1).Trim());
        Assert.Equal("line1", Row(bridge, 2));
        Feed(bridge, "\x1b[2;1H\x1b[1M"); // delete it again
        Assert.Equal("line1", Row(bridge, 1));
        Assert.Equal("line2", Row(bridge, 2));
    }

    /// <summary>Items 90/96: insert mode (CSI 4 h) shifts existing chars right on print.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(132)]
    public void InsertMode_ShiftsCharsRight(int cols)
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        if (cols == 132) Feed(bridge, "\x1b[?40h\x1b[?3h");
        Feed(bridge, "abcdef\x1b[1;3H\x1b[4hXY\x1b[4l");
        Assert.StartsWith("abXYcdef", Row(bridge, 0));
    }

    /// <summary>Items 91/97: DCH (CSI P) deletes chars, shifting the tail left.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(132)]
    public void DeleteCharacter_ShiftsTailLeft(int cols)
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        if (cols == 132) Feed(bridge, "\x1b[?40h\x1b[?3h");
        Feed(bridge, "abcdef\x1b[1;3H\x1b[2P");
        Assert.StartsWith("abef", Row(bridge, 0));
    }

    /// <summary>Items 94/100: ICH (CSI @) inserts blanks, shifting the tail right.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(132)]
    public void InsertCharacter_ShiftsTailRight(int cols)
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        if (cols == 132) Feed(bridge, "\x1b[?40h\x1b[?3h");
        Feed(bridge, "abcdef\x1b[1;3H\x1b[2@");
        Assert.StartsWith("ab  cdef", Row(bridge, 0));
    }

    /// <summary>Items 92/98: right-column stagger — printing at the last column wraps cleanly.</summary>
    [Theory]
    [InlineData(80)]
    [InlineData(132)]
    public void RightColumn_WrapStagger(int cols)
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        if (cols == 132) Feed(bridge, "\x1b[?40h\x1b[?3h");
        Feed(bridge, $"\x1b[1;{cols}HX\x1b[2;{cols}HY");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal('X', (char)t.Buffer.Lines[0][cols - 1].Code);
            Assert.Equal('Y', (char)t.Buffer.Lines[1][cols - 1].Code);
        }
    }

    // ---- Reset/self-test (menu 10) ----

    /// <summary>Item 105: RIS (ESC c) restores modes, clears screen, homes cursor.</summary>
    [Fact]
    public void Ris_RestoresDefaults()
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        Feed(bridge, "\x1b[?25l\x1b[1m\x1b[5;10r\x1b[12;30Htext");
        Feed(bridge, "\x1b" + "c");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.False(t.CursorHidden);
            Assert.Equal(0, t.Buffer.X);
            Assert.Equal(0, t.Buffer.Y);
            Assert.Equal(0, t.Buffer.ScrollTop);
            Assert.Equal(t.Rows - 1, t.Buffer.ScrollBottom);
            Assert.Equal(0, t.CurAttr >> 18);
        }
    }

    /// <summary>DECSTR (CSI ! p) soft-reset restores modes but KEEPS screen content.</summary>
    [Fact]
    public void Decstr_SoftReset_KeepsScreen()
    {
        var (bridge, _) = Bundle();
        using var b = bridge;
        Feed(bridge, "keepme\x1b[1m\x1b[?6h\x1b[!p");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.False(t.OriginMode);
            Assert.Equal(0, t.CurAttr >> 18);
        }
        Assert.Contains("keepme", Row(bridge, 0));
    }
}
