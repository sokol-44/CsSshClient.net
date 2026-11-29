using System.Text;
using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// 0.1.1 T7: deterministic random-byte fuzz — seeded PRNG streams (64 KiB each)
/// fed through TerminalBridge in random slice sizes, mimicking network packet
/// boundaries splitting UTF-8/escape sequences arbitrarily. Contract: no
/// exception, no hang, cursor stays in bounds, buffer bookkeeping consistent,
/// and the parser accepts a valid DSR afterwards. Mangled output is allowed —
/// robustness, not correctness, is asserted (docs/prompt/0.1.0/06 fuzz clause).
/// </summary>
public sealed class RandomByteFuzzTests
{
    /// <summary>
    /// Response sink capturing engine DSR replies (recovery probe).
    /// Synchronous recording: SendAsync completes inline, so replies emitted
    /// during Feed are visible before it returns — no drain race under
    /// parallel test load (thread-pool recording + bounded Drain starved).
    /// </summary>
    private sealed class ResponseSink : ISshSession
    {
        public List<byte[]> Sent { get; } = new();
        public bool IsConnected => true;
        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<string>? Disconnected { add { } remove { } }
        public Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }
        public Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }
        public Task ConnectAsync(SessionProfile p, uint c, uint r, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>Fixed seed list — deterministic, reproducible failures.</summary>
    public static TheoryData<int> Seeds => new() { 1, 42, 1337, 0x5EED, 20261122 };

    /// <summary>
    /// Feeds 64 KiB of PRNG bytes in random 1..4096-byte slices under a watchdog.
    /// Asserts invariants after every slice batch and parser recovery at the end.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void RandomBytes_NoCrash_InvariantsHold_ParserRecovers(int seed)
    {
        var rng = new Random(seed);
        var data = new byte[64 * 1024];
        rng.NextBytes(data);

        var sink = new ResponseSink();
        using var bridge = new TerminalBridge();
        bridge.Attach(sink);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var offset = 0;
        while (offset < data.Length)
        {
            // Random slice sizes split multi-byte sequences mid-stream.
            var len = Math.Min(rng.Next(1, 4097), data.Length - offset);
            lock (bridge.AcquireLock())
            {
                // Feed(byte[], len) always parses from index 0 — copy the slice.
                var slice = data.AsSpan(offset, len).ToArray();
                bridge.Terminal.Feed(slice, slice.Length);
            }
            offset += len;

            // Watchdog: 64 KiB must parse in well under 30 s even on slow CI.
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(30), $"Fuzz hang suspected (seed {seed}, offset {offset}).");

            // Cheap invariants every slice: cursor and scroll bookkeeping in bounds.
            lock (bridge.AcquireLock())
            {
                var t = bridge.Terminal;
                Assert.InRange(t.Buffer.X, 0, t.Cols);
                Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
                Assert.True(t.Buffer.YDisp >= 0);
                Assert.True(t.Buffer.YBase >= t.Buffer.YDisp);
                Assert.True(t.Buffer.Lines.Length >= t.Rows);
            }
        }

        // Recovery: a valid DSR must round-trip after the hostile stream.
        // CAN-abort any pending sequence first: the DSR's ESC alone would
        // legitimately unhook a pending DCS and emit DECRPSS — a probe
        // artifact, not a parser wedge.
        sink.Sent.Clear();
        lock (bridge.AcquireLock())
        {
            var can = new byte[] { 0x18 };
            bridge.Terminal.Feed(can, can.Length);
        }
        sink.Sent.Clear();
        var dsr = "\x1b[6n"u8.ToArray();
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(dsr, dsr.Length);
        }
        var response = Encoding.ASCII.GetString(Assert.Single(sink.Sent));
        Assert.Matches(@"^\x1b\[\d+;\d+R$", response);
    }

    /// <summary>
    /// Biased fuzz: random bytes interleaved with escape introducers (ESC, CSI,
    /// OSC, DCS) so the stream spends more time inside parser states than pure
    /// urandom does. Same robustness contract.
    /// </summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void EscapeBiasedBytes_NoCrash_ParserRecovers(int seed)
    {
        var rng = new Random(seed);
        var introducers = new[] { "\x1b[", "\x1b]", "\x1bP", "\x1b(", "\x1b#", "\x1b" };
        var sb = new StringBuilder();
        while (sb.Length < 64 * 1024)
        {
            // 1/3 introducer + random parameter soup, 2/3 raw random bytes.
            if (rng.Next(3) == 0)
            {
                sb.Append(introducers[rng.Next(introducers.Length)]);
                for (var i = rng.Next(0, 24); i > 0; i--)
                {
                    sb.Append((char)rng.Next(0x20, 0x7f));
                }
            }
            else
            {
                for (var i = rng.Next(1, 512); i > 0; i--)
                {
                    sb.Append((char)rng.Next(0, 256));
                }
            }
        }

        // Latin-1 encode: one byte per char keeps the raw-byte distribution.
        var data = Encoding.Latin1.GetBytes(sb.ToString());
        var sink = new ResponseSink();
        using var bridge = new TerminalBridge();
        bridge.Attach(sink);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var offset = 0;
        while (offset < data.Length)
        {
            var len = Math.Min(rng.Next(1, 4097), data.Length - offset);
            var slice = data.AsSpan(offset, len).ToArray();
            lock (bridge.AcquireLock())
            {
                bridge.Terminal.Feed(slice, slice.Length);
            }
            offset += len;
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(30), $"Biased fuzz hang (seed {seed}).");
        }

        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            Assert.InRange(t.Buffer.X, 0, t.Cols);
            Assert.InRange(t.Buffer.Y, 0, t.Rows - 1);
        }
        sink.Sent.Clear();
        lock (bridge.AcquireLock())
        {
            var can = new byte[] { 0x18 };
            bridge.Terminal.Feed(can, can.Length);
        }
        sink.Sent.Clear();
        var dsr = "\x1b[6n"u8.ToArray();
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(dsr, dsr.Length);
        }
        Assert.Matches(@"^\x1b\[\d+;\d+R$", Encoding.ASCII.GetString(Assert.Single(sink.Sent)));
    }
}
