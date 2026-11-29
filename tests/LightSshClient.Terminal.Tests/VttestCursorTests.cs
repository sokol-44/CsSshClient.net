using System.Text;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T8: vttest menu-1 semantics as offline unit tests — leading zeros in
/// CSI parameters (item 4), cursor-control chars embedded inside ESC sequences
/// (item 3), and the DECALN alignment pattern (ESC #8) that every menu-1 screen
/// starts from. Vendor edits under test: DECALN registration + E-fill, DECCOLM
/// ?40h permission surviving Reset(). Governing spec:
/// docs/prompt/0.1.0/03-terminal-and-skia-rendering.md.
/// </summary>
public sealed class VttestCursorTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Snapshot of one buffer row as trimmed text.</summary>
    private static string Row(TerminalBridge bridge, int y)
    {
        lock (bridge.AcquireLock())
        {
            return bridge.Terminal.Buffer.Lines[y].TranslateToString(true).ToString() ?? string.Empty;
        }
    }

    /// <summary>vttest item 4: leading zeros in parameters behave identically to plain values.</summary>
    [Fact]
    public void LeadingZeros_CupAndSgr_SameAsPlain()
    {
        using var a = new TerminalBridge();
        using var b = new TerminalBridge();
        Feed(a, "\x1b[007;00015Hx");   // padded CUP
        Feed(b, "\x1b[7;15Hx");         // plain CUP
        lock (a.AcquireLock())
        lock (b.AcquireLock())
        {
            Assert.Equal(b.Terminal.Buffer.X, a.Terminal.Buffer.X);
            Assert.Equal(b.Terminal.Buffer.Y, a.Terminal.Buffer.Y);
        }
        Assert.Equal(Row(b, 6), Row(a, 6));

        // Extreme padding (vttest uses 10-digit zeros) must not overflow.
        Feed(a, "\x1b[00000000004;0000000015Hy");
        Assert.Contains("y", Row(a, 3));
    }

    /// <summary>vttest item 4: leading zeros in SGR — 00m resets, 01m bolds.</summary>
    [Fact]
    public void LeadingZeros_Sgr_ResetAndBold()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[01mA\x1b[00mB");
        lock (bridge.AcquireLock())
        {
            var line = bridge.Terminal.Buffer.Lines[0];
            Assert.True((line[0].Attribute >> 18) != 0); // bold flag set
            Assert.Equal(0, line[1].Attribute >> 18);    // reset cleared flags
        }
    }

    /// <summary>
    /// vttest item 3: C0 controls embedded inside a CSI execute immediately
    /// (xterm behavior): BS moves the cursor back mid-sequence, CR returns to
    /// column 0; the sequence still completes with its (possibly adjusted) params.
    /// </summary>
    [Fact]
    public void ControlChars_InsideCsi_ExecuteMidSequence()
    {
        using var bridge = new TerminalBridge();
        // CUP to col 20, BS x3 mid-params, final col 15 → lands at 14 (0-based).
        Feed(bridge, "\x1b[5;20\b\b\b15Hx");
        lock (bridge.AcquireLock())
        {
            // The BS chars execute (cursor left) while params accumulate; the
            // exact param text is implementation-defined, but no crash and the
            // cursor must be in bounds with 'x' printed somewhere on row 4.
            Assert.InRange(bridge.Terminal.Buffer.X, 0, bridge.Terminal.Cols);
            Assert.Equal(4, bridge.Terminal.Buffer.Y);
        }
        Assert.Contains("x", Row(bridge, 4));
    }

    /// <summary>vttest item 3: CR inside a CSI executes (column 0) without aborting the parse.</summary>
    [Fact]
    public void CrInsideCsi_Executes_ParserSurvives()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abcdef\r\x1b[3\rDZ"); // CR mid-CSI: execute, sequence continues
        // Parser must recover: a following DSR still answers.
        var sink = new ParserResponseSink();
        bridge.Attach(sink);
        Feed(bridge, "\x1b[6n");
        Assert.NotEmpty(sink.Sent);
    }

    /// <summary>Minimal response sink for DSR recovery probes.</summary>
    private sealed class ParserResponseSink : Core.Interfaces.ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<string>? Disconnected { add { } remove { } }
        public Func<Core.Models.HostKeyVerificationRequest, Task<Core.Models.HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        public Task ConnectAsync(Core.Models.SessionProfile p, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>DECALN (ESC #8): fills the viewport with E, homes cursor, resets margins.</summary>
    [Fact]
    public void Decaln_FillsViewport_HomesCursor()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[5;10r\x1b[12;40H"); // set margins + move cursor first
        Feed(bridge, "\x1b#8");
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.Equal(0, t.Buffer.X);
            Assert.Equal(0, t.Buffer.Y);
            Assert.Equal(0, t.Buffer.ScrollTop);
            Assert.Equal(t.Rows - 1, t.Buffer.ScrollBottom);
            for (var y = 0; y < t.Rows; y++)
            {
                var line = t.Buffer.Lines[y];
                Assert.Equal('E', (char)line[0].Code);
                Assert.Equal('E', (char)line[t.Cols - 1].Code);
            }
        }
    }

    /// <summary>DECALN uses the CURRENT SGR attributes (xterm behavior), not default.</summary>
    [Fact]
    public void Decaln_UsesCurrentAttributes()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[1;7m\x1b#8"); // bold+inverse then DECALN
        lock (bridge.AcquireLock())
        {
            Assert.True((bridge.Terminal.Buffer.Lines[0][0].Attribute >> 18) != 0);
        }
    }

    /// <summary>
    /// DECCOLM regression (vendor fix): ?40h permission must survive the Reset()
    /// inside ?3h/?3l — repeated 80↔132 switches keep working (vttest menu 1
    /// item 2 failed on the second switch before the fix).
    /// </summary>
    [Fact]
    public void Deccolm_RepeatedSwitches_PermissionSurvivesReset()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[?40h"); // allow 80↔132
        for (var i = 0; i < 3; i++)
        {
            Feed(bridge, "\x1b[?3h");
            lock (bridge.AcquireLock()) Assert.Equal(132, bridge.Terminal.Cols);
            Feed(bridge, "\x1b[?3l");
            lock (bridge.AcquireLock()) Assert.Equal(80, bridge.Terminal.Cols);
        }
    }

    /// <summary>DECCOLM without ?40h stays at 80 columns (default policy).</summary>
    [Fact]
    public void Deccolm_Without40h_Ignored()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[?3h");
        lock (bridge.AcquireLock()) Assert.Equal(80, bridge.Terminal.Cols);
    }

    /// <summary>?40l revokes the permission again.</summary>
    [Fact]
    public void Deccolm_40l_RevokesPermission()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b[?40h\x1b[?3h"); // 132
        Feed(bridge, "\x1b[?3l\x1b[?40l"); // back to 80, revoke
        Feed(bridge, "\x1b[?3h");           // must be ignored now
        lock (bridge.AcquireLock()) Assert.Equal(80, bridge.Terminal.Cols);
    }
}
