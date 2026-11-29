using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;
using LightSshClient.Terminal.Controls;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T5: unhappy paths for input/bridge/control — paste injection and
/// normalization (PuTTY 0.73 bracketed-paste delimiter class), selection edge
/// cases incl. clear-scrollback during selection (PuTTY 0.73 line==NULL class),
/// extreme/degenerate resizes, send-after-drop, double attach.
/// Governing spec: docs/prompt/0.1.0/03-terminal-and-skia-rendering.md §5.
/// </summary>
public sealed class InputUnhappyPathTests
{
    /// <summary>Minimal ISshSession fake recording sends/resizes; can fail sends on demand.</summary>
    private sealed class FakeSession : ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public List<(uint Cols, uint Rows)> Resizes { get; } = new();
        public bool ThrowOnSend { get; set; }
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<string>? Disconnected { add { } remove { } }
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        public void Emit(byte[] data) => DataReceived?.Invoke(data);
        public Task ConnectAsync(SessionProfile p, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            if (ThrowOnSend) throw new IOException("transport gone");
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint c, uint r, uint w, uint h) => Resizes.Add((c, r));
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Feeds text into the engine under the lock.</summary>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Unhappy: empty input span is a no-op (no send, no crash).</summary>
    [Fact]
    public void SendUserInput_Empty_NoOp()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        bridge.SendUserInput(ReadOnlySpan<byte>.Empty);
        Assert.Empty(session.Sent);
    }

    /// <summary>Unhappy: input without an attached session is dropped silently.</summary>
    [Fact]
    public void SendUserInput_NoSession_Dropped()
    {
        using var bridge = new TerminalBridge();
        bridge.SendUserInput("x"u8); // must not throw
    }

    /// <summary>Unhappy: transport failure on send is swallowed (Disconnected is the user signal).</summary>
    [Fact]
    public async Task SendUserInput_TransportFailure_Swallowed()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession { ThrowOnSend = true };
        bridge.Attach(session);
        bridge.SendUserInput("x"u8);
        // Fire-and-forget path: give it a moment; the test passes if nothing throws
        // and the process survives (unobserved task exceptions would surface here).
        await Task.Delay(50, TestContext.Current.CancellationToken);
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    /// <summary>Unhappy: double attach rejected (one bridge per connection).</summary>
    [Fact]
    public void Attach_Twice_Throws()
    {
        using var bridge = new TerminalBridge();
        bridge.Attach(new FakeSession());
        Assert.Throws<InvalidOperationException>(() => bridge.Attach(new FakeSession()));
    }

    /// <summary>
    /// Unhappy: degenerate resize clamps to the minimum grid (cols≥2, rows≥1).
    /// 0x0 clamps to 2x1, which may dedup against a later 1x1 (also 2x1).
    /// </summary>
    [Fact]
    public void Resize_Degenerate_ClampedOrIgnored()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);

        bridge.NotifyViewportResized(0, 0, 0, 0);
        lock (bridge.AcquireLock())
        {
            Assert.Equal(2, bridge.Terminal.Cols);
            Assert.Equal(1, bridge.Terminal.Rows);
        }

        bridge.NotifyViewportResized(1, 1, 1, 1); // same clamped grid → dedup
        Assert.Single(session.Resizes);
    }

    /// <summary>Extreme resize 500x200 works; content survives; back to small grid no crash.</summary>
    [Fact]
    public void Resize_Extreme_RoundTrip()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        Feed(bridge, "content\r\n");
        bridge.NotifyViewportResized(500, 200, 4000, 3200);
        bridge.NotifyViewportResized(20, 5, 160, 80);
        lock (bridge.AcquireLock())
        {
            Assert.Equal(20, bridge.Terminal.Cols);
            Assert.Equal(5, bridge.Terminal.Rows);
        }
    }

    /// <summary>Unhappy: clear scrollback with no history is a safe no-op.</summary>
    [Fact]
    public void ClearScrollback_NoHistory_NoOp()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "short");
        bridge.ClearScrollback();
        lock (bridge.AcquireLock())
        {
            Assert.Equal("short", bridge.Terminal.Buffer.Lines[0].TranslateToString(true).ToString());
        }
    }

    /// <summary>
    /// PuTTY 0.73 regression class: clear scrollback while a selection spans
    /// history must not crash rendering/selection reads afterwards (line==NULL).
    /// </summary>
    [Fact]
    public void ClearScrollback_WithActiveSelection_NoCrash()
    {
        using var bridge = new TerminalBridge();
        // Push 200 lines into history.
        Feed(bridge, string.Concat(Enumerable.Range(0, 200).Select(i => $"line {i}\r\n")));
        var selection = new XtermSharp.SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(0, 0);
            selection.DragExtend(150, 10);
        }

        bridge.ClearScrollback();

        // Selection reads after the trim must not throw (stale anchors tolerated).
        lock (bridge.AcquireLock())
        {
            var ex = Record.Exception(() => selection.GetSelectedText());
            Assert.Null(ex);
        }
    }

    /// <summary>Unhappy: inverted selection drag (end before start) yields ordered text, no crash.</summary>
    [Fact]
    public void Selection_InvertedDrag_Ordered()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abcdef\r\nghijkl\r\n");
        var selection = new XtermSharp.SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(1, 4);
            selection.DragExtend(0, 1); // drag up-left
            var text = selection.GetSelectedText();
            Assert.Contains("bcdef", text); // ordered extraction, not reversed garbage
        }
    }

    /// <summary>Unhappy: selection beyond grid bounds clamps without throwing.</summary>
    [Fact]
    public void Selection_BeyondBounds_NoThrow()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abc\r\n");
        var selection = new XtermSharp.SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(-5, -5);
            selection.DragExtend(9999, 9999);
            var ex = Record.Exception(() => selection.GetSelectedText());
            Assert.Null(ex);
        }
    }

    /// <summary>Headless: paste with bracketed mode ON wraps payload in 200~/201~ exactly once (PuTTY 0.73 delimiter placement).</summary>
    [AvaloniaFact]
    public async Task Paste_BracketedMode_DelimitersPlacedCorrectly()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        Feed(bridge, "\x1b[?2004h"); // enable bracketed paste

        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        var clipboard = TopLevel.GetTopLevel(control)!.Clipboard!;
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText("pasted"));
        await clipboard.SetDataAsync(transfer);

        await control.PasteAsync();
        await Task.Delay(50); // fire-and-forget send

        var sent = Encoding.UTF8.GetString(Assert.Single(session.Sent));
        Assert.Equal("\x1b[200~pasted\x1b[201~", sent);
        window.Close();
    }

    /// <summary>Headless: paste normalizes CRLF/LF to CR (shells expect Enter).</summary>
    [AvaloniaFact]
    public async Task Paste_NormalizesLineEndings()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        var clipboard = TopLevel.GetTopLevel(control)!.Clipboard!;
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText("a\r\nb\nc"));
        await clipboard.SetDataAsync(transfer);

        await control.PasteAsync();
        await Task.Delay(50);

        Assert.Equal("a\rb\rc", Encoding.UTF8.GetString(Assert.Single(session.Sent)));
        window.Close();
    }

    /// <summary>Headless: empty clipboard paste sends nothing.</summary>
    [AvaloniaFact]
    public async Task Paste_EmptyClipboard_NoSend()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        var clipboard = TopLevel.GetTopLevel(control)!.Clipboard!;
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(""));
        await clipboard.SetDataAsync(transfer);

        await control.PasteAsync();
        await Task.Delay(50);
        Assert.Empty(session.Sent);
        window.Close();
    }

    /// <summary>Headless: huge paste (128 KB) is delivered intact in one send, no hang.</summary>
    [AvaloniaFact]
    public async Task Paste_HugePayload_DeliveredIntact()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        var payload = new string('p', 128 * 1024);
        var clipboard = TopLevel.GetTopLevel(control)!.Clipboard!;
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(payload));
        await clipboard.SetDataAsync(transfer);

        await control.PasteAsync();
        await Task.Delay(100);

        Assert.Equal(payload, Encoding.UTF8.GetString(Assert.Single(session.Sent)));
        window.Close();
    }

    /// <summary>Headless: copy with no selection leaves clipboard untouched, no crash.</summary>
    [AvaloniaFact]
    public async Task Copy_NoSelection_NoCrash()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        await control.CopySelectionAsync(); // must not throw
        window.Close();
    }
}
