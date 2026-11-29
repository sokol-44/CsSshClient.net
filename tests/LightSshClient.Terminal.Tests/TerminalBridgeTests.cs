using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Gate 3: bridge feed/resize/dirty-flag contract and engine response routing,
/// exercised against a fake ISshSession (no network). Also pins the vttest
/// first-screen sequence set observed live on the test rig (docs/prompt/0.1.0/06 §3).
/// </summary>
public sealed class TerminalBridgeTests
{
    /// <summary>Minimal ISshSession fake recording sends/resizes; raises events on demand.</summary>
    private sealed class FakeSession : ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public List<(uint Cols, uint Rows)> Resizes { get; } = new();
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<string>? Disconnected;
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

        /// <summary>Simulates inbound remote bytes.</summary>
        public void Emit(byte[] data) => DataReceived?.Invoke(data);

        /// <summary>Simulates transport closure.</summary>
        public void Drop(string reason) => Disconnected?.Invoke(reason);

        public Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default)
            => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
            => Resizes.Add((columns, rows));
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Feed lands in the engine buffer; dirty flag is set and consumed once.</summary>
    [Fact]
    public void Feed_UpdatesBuffer_AndDirtyFlag()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        Assert.True(bridge.ConsumeDirty()); // initial frame is dirty

        session.Emit("hello"u8.ToArray());

        Assert.True(bridge.ConsumeDirty());
        Assert.False(bridge.ConsumeDirty()); // consumed exactly once
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0].TranslateToString(trimRight: true).ToString();
            Assert.Equal("hello", line);
        }
    }

    /// <summary>Resize changes the grid and notifies the remote exactly once per change.</summary>
    [Fact]
    public void Resize_NotifiesRemote_OncePerChange()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        bridge.NotifyViewportResized(100, 30, 800, 600);
        bridge.NotifyViewportResized(100, 30, 800, 600); // no-op: same grid

        Assert.Single(session.Resizes);
        Assert.Equal((100u, 30u), session.Resizes[0]);
        lock (bridge.AcquireLock())
        {
            Assert.Equal(100, bridge.Terminal.Cols);
            Assert.Equal(30, bridge.Terminal.Rows);
        }
    }

    /// <summary>Engine responses (DSR cursor position report) route to SendAsync.</summary>
    [Fact]
    public void DeviceStatusReport_RoutesToSession()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        // CSI 6 n → engine must answer CSI row;col R (1-based).
        session.Emit("\x1b[6n"u8.ToArray());

        // Fire-and-forget reply path: bounded wait under parallel load.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (session.Sent.Count == 0 && sw.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(1);
        }
        var response = Assert.Single(session.Sent);
        Assert.Equal("\x1b[1;1R", Encoding.ASCII.GetString(response));
    }

    /// <summary>
    /// Milestone 5: large packets are fed in lock-released slices; the parser
    /// state machine must survive slice boundaries mid-sequence. A single
    /// 12 KB packet of interleaved text + SGR + CJK must land byte-perfect.
    /// </summary>
    [Fact]
    public void Feed_LargePacket_SlicedMidSequence_ParsesCorrectly()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        // ~12 KB: forces multiple 512-byte slices with arbitrary boundaries.
        var chunk = Encoding.UTF8.GetBytes("abc\x1b[31m漢字\x1b[0m def\r\n");
        var packet = new byte[chunk.Length * 300];
        for (var i = 0; i < 300; i++)
        {
            chunk.CopyTo(packet, i * chunk.Length);
        }

        session.Emit(packet);

        lock (bridge.AcquireLock())
        {
            // Every written row must contain the exact repeated pattern; a
            // broken slice boundary would corrupt colors or split glyphs.
            // Assert cell-by-cell: wide-glyph spacers (Width=0) are not text.
            var lines = bridge.Terminal.Buffer.Lines;
            var row = lines[^2]; // last written row (cursor sits on the next)
            Assert.Equal('a', (char)row[0].Code);
            Assert.Equal('b', (char)row[1].Code);
            Assert.Equal('c', (char)row[2].Code);
            Assert.Equal(0x6F22, row[3].Code); // 漢
            Assert.Equal(2, row[3].Width);     // wide glyph intact
            Assert.Equal(0, row[4].Width);     // spacer
            Assert.Equal(0x5B57, row[5].Code); // 字
            Assert.Equal(2, row[5].Width);
            Assert.Equal(' ', (char)row[7].Code);
            Assert.Equal('d', (char)row[8].Code);
            Assert.Equal(0, row[0].Attribute >> 18); // SGR reset applied (no flags)
        }
    }

    /// <summary>UTF-8 multibyte sequence split across two callbacks still decodes.</summary>
    [Fact]
    public void Feed_SplitUtf8AcrossPackets_Decodes()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        var bytes = Encoding.UTF8.GetBytes("x漢y");
        // Split inside 漢 (E6 BC A2): first packet ends after E6 BC.
        session.Emit(bytes[..4]);
        session.Emit(bytes[4..]);

        lock (bridge.AcquireLock())
        {
            var row = bridge.Terminal.Buffer.Lines[0];
            Assert.Equal('x', (char)row[0].Code);
            Assert.Equal(0x6F22, row[1].Code); // full glyph, not a replacement char
            Assert.Equal(2, row[1].Width);
            Assert.Equal(0, row[2].Width);     // spacer
            Assert.Equal('y', (char)row[3].Code);
            Assert.Equal(4, bridge.Terminal.Buffer.X);
        }
    }

    /// <summary>User input forwards verbatim to the session.</summary>
    [Fact]
    public void SendUserInput_ForwardsBytes()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        bridge.SendUserInput("ls\r"u8);

        // SendUserInput is fire-and-forget (SendAsyncSafe); under parallel
        // test load the thread-pool continuation can lag — bounded wait
        // instead of a flaky immediate assert.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (session.Sent.Count == 0 && sw.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(1);
        }
        Assert.Equal("ls\r"u8.ToArray(), Assert.Single(session.Sent));
    }

    /// <summary>OSC title changes surface via TitleChanged; BEL via BellRang.</summary>
    [Fact]
    public void TitleAndBell_EventsRaised()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        string? title = null;
        var bells = 0;
        bridge.TitleChanged += t => title = t;
        bridge.BellRang += () => bells++;

        session.Emit(Encoding.UTF8.GetBytes("\x1b]0;my title\x07\x07"));

        Assert.Equal("my title", title);
        Assert.Equal(1, bells); // OSC terminator BEL is consumed by the parser; only the standalone BEL rings
    }

    /// <summary>Disconnect appends a visible notice to the buffer.</summary>
    [Fact]
    public void Disconnect_AppendsNotice()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Drop("Connection closed.");
        bridge.ConsumeDirty();

        lock (bridge.AcquireLock())
        {
            // Notice starts with CRLF: it lands on row 1, below the (empty) cursor row.
            var text = bridge.Terminal.Buffer.Lines[1].TranslateToString(trimRight: true).ToString();
            Assert.Contains("connection closed", text);
        }
    }

    /// <summary>Dispose detaches: later session events must not touch the engine.</summary>
    [Fact]
    public void Dispose_DetachesEvents()
    {
        var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        bridge.Dispose();
        bridge.ConsumeDirty();

        session.Emit("after dispose"u8.ToArray());

        Assert.False(bridge.ConsumeDirty()); // no feed happened
    }

    /// <summary>
    /// vttest 2.7 first-screen burst (recorded live, docs/prompt/0.1.0/06 §3): DEC private-mode
    /// resets, scroll-region reset, SGR reset, charset select, ED clear, absolute
    /// cursor positioning. The engine must parse all of it and land the cursor
    /// where vttest puts it (title row 3, col 10 → zero-based 2,9).
    /// </summary>
    [Fact]
    public void VttestFirstScreen_ParsesCleanly()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Emit(Encoding.UTF8.GetBytes(
            "\x1b[0c\x1b[?1l\x1b[?3l\x1b[?4l\x1b[?5l\x1b[?6l\x1b[?7h\x1b[?8l\x1b[?40h\x1b[?45l" +
            "\x1b[r\x1b[0m\x1bG\x1b[2J\x1b[3;10HVT100 test program, version 2.7 (20241208)" +
            "\x1b[4;10HLine speed 38400bd \x1b[5;10HChoose test type:\x1b[6;1H\x1b[0J"));

        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(0, buffer.X);  // burst ends with CSI 6;1H + ED: cursor at row 6 col 1 (zero-based 5,0)
            Assert.Equal(5, buffer.Y);
            Assert.Contains("VT100 test program", buffer.Lines[2].TranslateToString(true).ToString());
            Assert.Contains("Choose test type:", buffer.Lines[4].TranslateToString(true).ToString());
            Assert.True(bridge.Terminal.Wraparound); // ?7h
        }
    }

    /// <summary>DECCKM mode flag flips with CSI ?1h/l — KeyMapper depends on it.</summary>
    [Fact]
    public void ApplicationCursorMode_TracksDecckm()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Emit("\x1b[?1h"u8.ToArray());
        lock (bridge.AcquireLock()) Assert.True(bridge.Terminal.ApplicationCursor);

        session.Emit("\x1b[?1l"u8.ToArray());
        lock (bridge.AcquireLock()) Assert.False(bridge.Terminal.ApplicationCursor);
    }

    /// <summary>Bracketed paste mode flag tracks CSI ?2004h/l — paste path depends on it.</summary>
    [Fact]
    public void BracketedPasteMode_TracksMode()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Emit("\x1b[?2004h"u8.ToArray());
        lock (bridge.AcquireLock()) Assert.True(bridge.Terminal.BracketedPasteMode);

        session.Emit("\x1b[?2004l"u8.ToArray());
        lock (bridge.AcquireLock()) Assert.False(bridge.Terminal.BracketedPasteMode);
    }

    /// <summary>ClearScrollback drops history but keeps the visible screen and cursor.</summary>
    [Fact]
    public void ClearScrollback_KeepsViewport_DropsHistory()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        // 60 CRLF-terminated lines on a 24-row grid → 37 history rows (YBase).
        session.Emit(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(1, 60).Select(i => $"line {i}\r\n"))));
        lock (bridge.AcquireLock())
        {
            Assert.True(bridge.Terminal.Buffer.YBase > 0);
        }

        bridge.ConsumeDirty();
        bridge.ClearScrollback();

        Assert.True(bridge.ConsumeDirty()); // repaint scheduled
        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(0, buffer.YBase);
            Assert.Equal(0, buffer.YDisp);
            Assert.Equal(bridge.Terminal.Rows, buffer.Lines.Length); // exactly the viewport
            Assert.Contains("line 60", buffer.Lines[^2].TranslateToString(true).ToString()); // last row = blank cursor row
        }
    }

    /// <summary>ClearScrollback while scrolled back re-anchors the view on the live screen.</summary>
    [Fact]
    public void ClearScrollback_WhileScrolledBack_SnapsToBottom()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Emit(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(1, 60).Select(i => $"line {i}\r\n"))));
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.ScrollLines(-10); // view history
            Assert.True(bridge.Terminal.Buffer.YDisp < bridge.Terminal.Buffer.YBase);
        }

        bridge.ClearScrollback();

        lock (bridge.AcquireLock())
        {
            var buffer = bridge.Terminal.Buffer;
            Assert.Equal(0, buffer.YDisp);
            Assert.Equal(0, buffer.YBase);
            Assert.Contains("line 60", buffer.Lines[^2].TranslateToString(true).ToString()); // last row = blank cursor row
        }
    }

    /// <summary>ClearScrollback on an empty/short buffer is a no-op (no dirty repaint).</summary>
    [Fact]
    public void ClearScrollback_NoHistory_NoOp()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        session.Emit("hello"u8.ToArray());
        bridge.ConsumeDirty();
        bridge.ClearScrollback();

        Assert.False(bridge.ConsumeDirty());
    }
}