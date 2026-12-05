using System.Diagnostics;
using CsSshClient.Core.Services;
using CsSshClient.Desktop.Services;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.40 T5: the trace bridge attaches one listener to the shared log writer
/// and detaches it on dispose, so Avalonia <c>LogToTrace()</c> output reaches
/// the session log without leaking listeners.
/// </summary>
public sealed class TraceLogBridgeTests
{
    /// <summary>Listener count round-trips and (in TRACE builds) output lands in the file.</summary>
    [Fact]
    public void TraceWritesThroughSharedWriter()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lsc-trace-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "session.log");
        try
        {
            using var sink = new LogFileSink(path);
            var before = TraceLogBridge.ListenerCount;

            using (var bridge = new TraceLogBridge(sink.Writer))
            {
                Assert.Equal(before + 1, TraceLogBridge.ListenerCount);
#if TRACE
                Trace.WriteLine("trace-marker-40ab");
                Trace.Flush();
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                Assert.Contains("trace-marker-40ab", reader.ReadToEnd());
#endif
            }

            Assert.Equal(before, TraceLogBridge.ListenerCount);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // Best-effort temp cleanup.
            }
        }
    }
}
