using LightSshClient.Core.Interfaces;
using LightSshClient.Core.Models;
using LightSshClient.Terminal.Bridge;

namespace LightSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: the vendored XtermSharp parser via <see cref="TerminalBridge"/>
/// (production feed path minus the network). Fresh 80x24 bridge per input;
/// input fed in slices derived from the input itself so packet-boundary
/// splitting is also exercised. Contract: NO exception may escape the parser
/// (robustness clause, docs/prompt/0.1.0/06); cursor/scroll invariants and a
/// DSR recovery probe are asserted afterwards. Violations throw
/// <see cref="FuzzAssertionException"/> which libFuzzer records as a crash.
/// </summary>
internal static class TerminalTarget
{
    /// <summary>Runs one input through a fresh terminal engine.</summary>
    /// <param name="data">Hostile byte stream (any content).</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        var sink = new ResponseSink();
        using var bridge = new TerminalBridge();
        bridge.Attach(sink);

        // Slice sizes derived from input bytes (1..512): deterministic per
        // input, so a minimized reproducer keeps its splitting behavior.
        var offset = 0;
        var i = 0;
        var array = data.ToArray();
        while (offset < array.Length)
        {
            var sliceLen = Math.Min(1 + (array[i++ % array.Length] % 512), array.Length - offset);
            var slice = array.AsSpan(offset, sliceLen).ToArray();
            lock (bridge.AcquireLock())
            {
                bridge.Terminal.Feed(slice, slice.Length);
            }
            offset += sliceLen;
        }

        // Invariants (mirrors RandomByteFuzzTests): cursor inside the grid,
        // scroll bookkeeping consistent.
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            if (t.Buffer.X < 0 || t.Buffer.X > t.Cols ||
                t.Buffer.Y < 0 || t.Buffer.Y >= t.Rows ||
                t.Buffer.YBase < t.Buffer.YDisp ||
                t.Buffer.Lines.Length < t.Rows)
            {
                throw new FuzzAssertionException(
                    $"terminal invariant violated: X={t.Buffer.X} Y={t.Buffer.Y} cols={t.Cols} rows={t.Rows} " +
                    $"YBase={t.Buffer.YBase} YDisp={t.Buffer.YDisp} lines={t.Buffer.Lines.Length}");
            }

            // Recovery probe: a valid DSR must round-trip after any hostile
            // stream — proves the parser state machine is not wedged.
            sink.Sent.Clear();
            // CAN first: aborts any pending sequence WITHOUT side effects.
            // Feeding the DSR's ESC directly into an unterminated DCS would
            // legitimately unhook it (DEC/xterm.js semantics) and emit a
            // DECRPSS reply alongside the CPR — a probe artifact, not a bug.
            var can = new byte[] { 0x18 };
            t.Feed(can, can.Length);
            sink.Sent.Clear();
            var dsr = "\x1b[6n"u8.ToArray();
            t.Feed(dsr, dsr.Length);
        }

        // 0.1.26 T4: exercise post-0.1.5 engine state under the same lock.
        // Color OSC / hyperlink / clipboard gate / reset sequences must not
        // wedge or throw (no replies expected for pure state sets).
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            // OSC 52 clipboard WRITE gate: default DENY (PuTTY-style security
            // gate, 0.1.7) — a write under the default must NOT raise the event.
            var writeRaised = false;
            Action<string> onWrite = _ => writeRaised = true;
            bridge.ClipboardWriteRequested += onWrite;
            t.Feed("\x1b]52;c;AAAA\x1b\\");
            t.Feed("\x1b]52;p;AAAA\x1b\\");
            bridge.ClipboardWriteRequested -= onWrite;
            if (writeRaised)
            {
                throw new FuzzAssertionException("OSC 52 clipboard write raised ClipboardWriteRequested under default deny gate");
            }

            // OSC 8 hyperlink: set URI then close (state machine + no-throw).
            t.Feed("\x1b]8;;http://example\x1b\\");
            t.Feed("\x1b]8;;\x1b\\");

            // Color OSC: palette set (4), fg/bg overrides (10/11/12), reset (104).
            t.Feed("\x1b]4;1;rgb:ff/00/00\x1b\\");
            t.Feed("\x1b]10;rgb:0000/0000/0000\x1b\\");
            t.Feed("\x1b]11;rgb:ffff/ffff/ffff\x1b\\");
            t.Feed("\x1b]12;rgb:ff/0000/0000\x1b\\");
            t.Feed("\x1b]104\x1b\\");

            // RIS + DECSTR full reset sequences.
            t.Feed("\x1bc");
            t.Feed("\x1b[!p");
        }
        if (sink.Sent.Count != 1 || !IsCpr(sink.Sent[0]))
        {
            throw new FuzzAssertionException(
                $"parser did not recover: DSR replies={sink.Sent.Count}" +
                (sink.Sent.Count > 0 ? $" first=[{Convert.ToHexString(sink.Sent[0])}]" : ""));
        }

        // 0.1.26 T4: ENQ (0x05) transmits the configured answerback via the
        // delegate (InputHandler ENQ branch); must round-trip, then stop — the
        // recovery assertion above already consumed the single DSR reply.
        lock (bridge.AcquireLock())
        {
            var t = bridge.Terminal;
            sink.Sent.Clear(); // recovery probe already validated the single DSR reply
            t.Answerback = "fuzz-answerback";
            var enq = "\x05"u8.ToArray();
            t.Feed(enq, enq.Length);
            if (sink.Sent.Count != 1)
            {
                throw new FuzzAssertionException($"ENQ answerback did not round-trip: replies={sink.Sent.Count}");
            }
        }
    }

    /// <summary>True when the reply is a well-formed CSI row;col R report.</summary>
    private static bool IsCpr(byte[] reply)
    {
        // ESC [ digits ; digits R — cheap manual scan, no regex allocation.
        if (reply.Length < 6 || reply[0] != 0x1b || reply[1] != (byte)'[' || reply[^1] != (byte)'R')
        {
            return false;
        }
        var semicolons = 0;
        for (var i = 2; i < reply.Length - 1; i++)
        {
            if (reply[i] == (byte)';') { semicolons++; }
            else if (reply[i] is < (byte)'0' or > (byte)'9') { return false; }
        }
        return semicolons == 1;
    }

    /// <summary>
    /// Captures engine replies (DSR/DA) for the recovery probe. Synchronous
    /// recording: SendAsync completes inline inside Feed, so replies are
    /// visible before Feed returns — no async gap, no drain, max throughput.
    /// </summary>
    private sealed class ResponseSink : ISshSession
    {
        /// <summary>Replies sent by the engine, in order.</summary>
        public List<byte[]> Sent { get; } = new();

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
        public ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default)
        {
            Sent.Add(data.ToArray());
            return ValueTask.CompletedTask;
        }
        /// <inheritdoc/>
        public void ResizeTerminal(uint c, uint r, uint w, uint h) { }
        /// <inheritdoc/>
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// Invariant violation inside a fuzz target: thrown deliberately so libFuzzer
/// records the input as a crash artifact (SharpFuzz reports any uncaught
/// exception). Never caught by the targets.
/// </summary>
internal sealed class FuzzAssertionException(string message) : Exception(message);
