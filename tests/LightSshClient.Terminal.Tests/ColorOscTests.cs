using System.Text;
using LightSshClient.Core.Services;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.7 T1/T2: palette OSCs (4/104) and default fg/bg/cursor OSCs
/// (10/11/12/110/111/112) — set/query/reset, malformed-spec safety, pair caps,
/// RIS/DECSTR reset paths. Supersedes the 0.1.1 no-op contract deliberately.
/// Engine-state asserts (no rendering); queries captured via a fake session.
/// </summary>
public sealed class ColorOscTests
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

    /// <summary>OSC 4 rgb: spec sets the palette entry (16-bit channels scaled to 8).</summary>
    [Fact]
    public void Osc4_RgbSpec_SetsPaletteEntry()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]4;1;rgb:ff/00/00\x07");
        lock (bridge.AcquireLock())
        {
            var c = bridge.Terminal.Palette[1];
            Assert.Equal((0xFF, 0x00, 0x00), (c.Red, c.Green, c.Blue));
        }
    }

    /// <summary>OSC 4 accepts #RRGGBB and short-channel rgb: forms; multiple pairs per sequence.</summary>
    [Theory]
    [InlineData("#00ff00", 0x00, 0xFF, 0x00)]
    [InlineData("#0f0", 0x00, 0xFF, 0x00)]
    [InlineData("rgb:f/0/0", 0xFF, 0x00, 0x00)]
    [InlineData("rgb:ffff/0000/0000", 0xFF, 0x00, 0x00)]
    [InlineData("#ffff00000000", 0xFF, 0x00, 0x00)]
    public void Osc4_SpecForms(string spec, int r, int g, int b)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, $"\x1b]4;5;{spec}\x07");
        lock (bridge.AcquireLock())
        {
            var c = bridge.Terminal.Palette[5];
            Assert.Equal(((byte)r, (byte)g, (byte)b), (c.Red, c.Green, c.Blue));
        }
    }

    /// <summary>Multiple index/spec pairs in one OSC 4 all apply.</summary>
    [Fact]
    public void Osc4_MultiplePairs()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]4;1;#ff0000;2;#00ff00;3;#0000ff\x07");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(0xFF, bridge.Terminal.Palette[1].Red);
            Assert.Equal(0xFF, bridge.Terminal.Palette[2].Green);
            Assert.Equal(0xFF, bridge.Terminal.Palette[3].Blue);
        }
    }

    /// <summary>OSC 104 with index resets one entry; parameterless resets all.</summary>
    [Fact]
    public void Osc104_ResetsOneOrAll()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]4;1;#ff0000;2;#00ff00\x07");
        Feed(bridge, "\x1b]104;1\x07");
        lock (bridge.AcquireLock())
        {
            var stock1 = XtermSharp.Color.DefaultAnsiColors[1];
            Assert.Equal(stock1.Red, bridge.Terminal.Palette[1].Red);
            Assert.Equal(0xFF, bridge.Terminal.Palette[2].Green); // untouched
        }

        Feed(bridge, "\x1b]104\x07"); // parameterless: reset all
        lock (bridge.AcquireLock())
        {
            var stock2 = XtermSharp.Color.DefaultAnsiColors[2];
            Assert.Equal(stock2.Green, bridge.Terminal.Palette[2].Green);
        }
    }

    /// <summary>OSC 4 query reports the current color as 16-bit rgb via the response path.</summary>
    [Fact]
    public void Osc4_Query_ReportsColor()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        Feed(bridge, "\x1b]4;1;rgb:ff/00/00\x07");
        session.Sent.Clear();
        Feed(bridge, "\x1b]4;1;?\x07");

        var response = Encoding.UTF8.GetString(session.Sent.SelectMany(b => b).ToArray());
        Assert.Contains("4;1;rgb:ffff/0000/0000", response);
    }

    /// <summary>Malformed specs are skipped safely; printing continues (0.1.5 hostile-input lesson).</summary>
    [Theory]
    [InlineData("\x1b]4;1;rgb:zz/00/00\x07")]      // non-hex channel
    [InlineData("\x1b]4;1;rgb:ff/00\x07")]          // missing channel
    [InlineData("\x1b]4;1;#12345\x07")]             // wrong hex length
    [InlineData("\x1b]4;256;#ff0000\x07")]          // index out of range
    [InlineData("\x1b]4;-1;#ff0000\x07")]           // negative index
    [InlineData("\x1b]4;1\x07")]                    // truncated tail
    [InlineData("\x1b]4;1;notacolor\x07")]          // unsupported form (X11 name gap)
    [InlineData("\x1b]104;999\x07")]                // reset index out of range
    public void MalformedSpecs_SkippedSafely(string osc)
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "a" + osc + "b");
        Assert.Equal("ab", Row(bridge, 0));
        lock (bridge.AcquireLock())
        {
            // Palette must be untouched by any malformed form.
            var stock = XtermSharp.Color.DefaultAnsiColors[1];
            Assert.Equal(stock.Red, bridge.Terminal.Palette[1].Red);
        }
    }

    /// <summary>Hostile pair count is capped — parse stays bounded, output continues.</summary>
    [Fact]
    public void Osc4_HugePairList_Bounded()
    {
        using var bridge = new TerminalBridge();
        var pairs = string.Join(";", Enumerable.Range(0, 2000).Select(i => $"{i % 256};#ff0000"));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Feed(bridge, "\x1b]4;" + pairs + "\x07ok");
        Assert.True(sw.ElapsedMilliseconds < 2000, $"pair flood took {sw.ElapsedMilliseconds} ms");
        Assert.Equal("ok", Row(bridge, 0));
    }

    /// <summary>OSC 10/11/12 set overrides; 110/111/112 reset them.</summary>
    [Fact]
    public void SpecialColors_SetAndReset()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]10;#ff0000\x07\x1b]11;#00ff00\x07\x1b]12;#0000ff\x07");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(0xFF, bridge.Terminal.ForegroundOverride!.Red);
            Assert.Equal(0xFF, bridge.Terminal.BackgroundOverride!.Green);
            Assert.Equal(0xFF, bridge.Terminal.CursorOverride!.Blue);
        }

        Feed(bridge, "\x1b]110\x07\x1b]111\x07\x1b]112\x07");
        lock (bridge.AcquireLock())
        {
            Assert.Null(bridge.Terminal.ForegroundOverride);
            Assert.Null(bridge.Terminal.BackgroundOverride);
            Assert.Null(bridge.Terminal.CursorOverride);
        }
    }

    /// <summary>OSC 10 continuation pairs target 11/12 in one sequence.</summary>
    [Fact]
    public void SpecialColors_ContinuationPairs()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]10;#ff0000;11;#00ff00;12;#0000ff\x07");
        lock (bridge.AcquireLock())
        {
            Assert.Equal(0xFF, bridge.Terminal.ForegroundOverride!.Red);
            Assert.Equal(0xFF, bridge.Terminal.BackgroundOverride!.Green);
            Assert.Equal(0xFF, bridge.Terminal.CursorOverride!.Blue);
        }
    }

    /// <summary>OSC 11 query reports the effective background (override or default).</summary>
    [Fact]
    public void Osc11_Query_ReportsEffectiveColor()
    {
        using var bridge = new TerminalBridge();
        var session = new FakeSession();
        bridge.Attach(session);
        Feed(bridge, "\x1b]11;rgb:00/ff/00\x07");
        session.Sent.Clear();
        Feed(bridge, "\x1b]11;?\x07");

        var response = Encoding.UTF8.GetString(session.Sent.SelectMany(b => b).ToArray());
        Assert.Contains("11;rgb:0000/ffff/0000", response);
    }

    /// <summary>RIS (ESC c) restores palette + overrides (spec §4 reset paths).</summary>
    [Fact]
    public void Ris_ResetsColors()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]4;1;#ff0000\x07\x1b]10;#00ff00\x07");
        Feed(bridge, "\x1b" + "c"); // NOTE: "\x1bc" would parse as greedy hex escape U+01BC
        lock (bridge.AcquireLock())
        {
            var stock = XtermSharp.Color.DefaultAnsiColors[1];
            Assert.Equal(stock.Red, bridge.Terminal.Palette[1].Red);
            Assert.Null(bridge.Terminal.ForegroundOverride);
        }
    }

    /// <summary>DECSTR (CSI !p) also restores theme colors (spec deviation from xterm, documented).</summary>
    [Fact]
    public void Decstr_ResetsColors()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "\x1b]4;1;#ff0000\x07\x1b]11;#00ff00\x07");
        Feed(bridge, "\x1b[!p");
        lock (bridge.AcquireLock())
        {
            var stock = XtermSharp.Color.DefaultAnsiColors[1];
            Assert.Equal(stock.Red, bridge.Terminal.Palette[1].Red);
            Assert.Null(bridge.Terminal.BackgroundOverride);
        }
    }

    /// <summary>ColorVersion moves on mutations (renderer cache key).</summary>
    [Fact]
    public void ColorVersion_IncrementsOnMutation()
    {
        using var bridge = new TerminalBridge();
        int v0;
        lock (bridge.AcquireLock()) v0 = bridge.Terminal.ColorVersion;
        Feed(bridge, "\x1b]4;1;#ff0000\x07");
        lock (bridge.AcquireLock()) Assert.True(bridge.Terminal.ColorVersion > v0);
    }

    /// <summary>Minimal fake session capturing engine responses (query path).</summary>
    private sealed class FakeSession : LightSshClient.Core.Interfaces.ISshSession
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