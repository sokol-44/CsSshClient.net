using System.Text;
using LightSshClient.Core.Services;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.7 T3: OSC 52 clipboard — security gates (write default DENY, read
/// default ALLOW), base64/UTF-8 validation, size caps, event routing through
/// the bridge, query response encoding. Engine never touches the clipboard.
/// </summary>
public sealed class Osc52ClipboardTests
{
    /// <summary>Creates a bridge with the given OSC 52 gates.</summary>
    private static TerminalBridge Create(bool allowWrite = false, bool allowRead = true)
        => new(new XtermSharp.TerminalOptions
        {
            Cols = 80, Rows = 24, Scrollback = 100, ConvertEol = false,
            TermName = "xterm-256color", AllowOsc52Write = allowWrite, AllowOsc52Read = allowRead
        });

    /// <summary>Feeds text under the terminal lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(bytes, bytes.Length);
    }

    /// <summary>OSC 52 payload for a text value.</summary>
    private static string Osc52(string text, string selection = "c")
        => $"\x1b]52;{selection};{Convert.ToBase64String(Encoding.UTF8.GetBytes(text))}\x07";

    /// <summary>Default gate: write denied — no event, one diagnostic line, never silent.</summary>
    [Fact]
    public void Write_DefaultDenied_LogsAndSkips()
    {
        using var bridge = Create();
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        var lines = new List<string>();
        void Sink(int level, string message) { lock (lines) lines.Add(message); }
        var oldLevel = DebugLog.Level;
        DebugLog.Level = DiagnosticLevel.Basic;
        DebugLog.AddSink(Sink);
        try
        {
            Feed(bridge, Osc52("hostile clipboard overwrite"));
        }
        finally
        {
            DebugLog.Level = oldLevel;
            DebugLog.RemoveSink(Sink);
        }

        Assert.Null(written);
        Assert.Contains(lines, l => l.Contains("OSC 52 clipboard write denied"));
    }

    /// <summary>Gate open: decoded text reaches the host event.</summary>
    [Fact]
    public void Write_Allowed_RaisesEvent()
    {
        using var bridge = Create(allowWrite: true);
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        Feed(bridge, Osc52("hello clipboard"));
        Assert.Equal("hello clipboard", written);
    }

    /// <summary>Selection targets c/p/empty all route to the clipboard; unknown targets ignored.</summary>
    [Theory]
    [InlineData("c", true)]
    [InlineData("p", true)]
    [InlineData("", true)]
    [InlineData("s", true)]
    [InlineData("x", false)]
    public void Write_SelectionTargets(string selection, bool expected)
    {
        using var bridge = Create(allowWrite: true);
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        Feed(bridge, Osc52("data", selection));
        Assert.Equal(expected ? "data" : null, written);
    }

    /// <summary>Invalid base64 is ignored safely (no event, no crash).</summary>
    [Fact]
    public void Write_InvalidBase64_Ignored()
    {
        using var bridge = Create(allowWrite: true);
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        // NOTE: "\x07after" would parse as greedy hex escape \x07a = 'z' — concatenate.
        Feed(bridge, "\x1b]52;c;!!!not-base64!!!\x07" + "after");
        Assert.Null(written);
        lock (bridge.AcquireLock())
        {
            Assert.Equal("after", bridge.Terminal.Buffer.Lines[0].TranslateToString(true).ToString());
        }
    }

    /// <summary>Invalid UTF-8 payload is rejected (strict decode, no U+FFFD soup).</summary>
    [Fact]
    public void Write_InvalidUtf8_Ignored()
    {
        using var bridge = Create(allowWrite: true);
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        var invalid = Convert.ToBase64String([0xFF, 0xFE, 0x80]);
        Feed(bridge, $"\x1b]52;c;{invalid}\x07");
        Assert.Null(written);
    }

    /// <summary>Payload over the 1 MiB decoded cap is ignored before allocation work.</summary>
    [Fact]
    public void Write_OverCap_Ignored()
    {
        using var bridge = Create(allowWrite: true);
        string? written = null;
        bridge.ClipboardWriteRequested += t => written = t;

        // 2 MiB of 'A' → base64 ~2.8M chars > 1.4M cap.
        var huge = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('A', 2 * 1024 * 1024)));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, $"\x1b]52;c;{huge}\x07");
        Assert.Null(written);
        Assert.True(sw.ElapsedMilliseconds < 5000);
    }

    /// <summary>Query default-allowed: event carries the selection for the host to answer.</summary>
    [Fact]
    public void Query_DefaultAllowed_RaisesEvent()
    {
        using var bridge = Create();
        string? queried = null;
        bridge.ClipboardQueryRequested += s => queried = s;

        Feed(bridge, "\x1b]52;c;?\x07");
        Assert.Equal("c", queried);
    }

    /// <summary>Query denied: empty-payload response so waiting apps don't hang.</summary>
    [Fact]
    public void Query_Denied_EmptyResponse()
    {
        using var bridge = Create(allowRead: false);
        var session = new ResponseSession();
        bridge.Attach(session);
        string? queried = null;
        bridge.ClipboardQueryRequested += s => queried = s;

        Feed(bridge, "\x1b]52;c;?\x07");
        Assert.Null(queried);
        var response = Encoding.UTF8.GetString(session.Sent.SelectMany(b => b).ToArray());
        Assert.Contains("52;c;", response);
        Assert.DoesNotContain(Convert.ToBase64String("x"u8.ToArray()), response);
    }

    /// <summary>Bridge query response base64-encodes UTF-8 and echoes the selection.</summary>
    [Fact]
    public void QueryResponse_EncodesAndSends()
    {
        using var bridge = Create();
        var session = new ResponseSession();
        bridge.Attach(session);

        bridge.SendClipboardQueryResponse("p", "clip text");
        var response = Encoding.UTF8.GetString(session.Sent.SelectMany(b => b).ToArray());
        Assert.Contains($"52;p;{Convert.ToBase64String(Encoding.UTF8.GetBytes("clip text"))}", response);

        session.Sent.Clear();
        bridge.SendClipboardQueryResponse("c", null); // empty clipboard → empty payload
        response = Encoding.UTF8.GetString(session.Sent.SelectMany(b => b).ToArray());
        Assert.Contains("52;c;\x1b\\", response);
    }

    /// <summary>Malformed OSC 52 forms never crash the parser; printing continues.</summary>
    [Theory]
    [InlineData("\x1b]52\x07")]              // no fields
    [InlineData("\x1b]52;c\x07")]            // no payload separator
    [InlineData("\x1b]52;c;\x07")]           // empty payload (not "?"): ignored
    public void MalformedForms_Recover(string osc)
    {
        using var bridge = Create(allowWrite: true);
        Feed(bridge, "a" + osc + "b");
        lock (bridge.AcquireLock())
        {
            Assert.Equal("ab", bridge.Terminal.Buffer.Lines[0].TranslateToString(true).ToString());
        }
    }

    /// <summary>Response-capturing fake session.</summary>
    private sealed class ResponseSession : LightSshClient.Core.Interfaces.ISshSession
    {
        /// <summary>Byte batches sent to the remote.</summary>
        public List<byte[]> Sent { get; } = [];

        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<string>? Disconnected { add { } remove { } }
        public bool IsConnected => true;
        public Func<LightSshClient.Core.Models.HostKeyVerificationRequest, Task<LightSshClient.Core.Models.HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        public Task ConnectAsync(LightSshClient.Core.Models.SessionProfile profile, uint cols, uint rows, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint cols, uint rows, uint widthPx, uint heightPx) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}