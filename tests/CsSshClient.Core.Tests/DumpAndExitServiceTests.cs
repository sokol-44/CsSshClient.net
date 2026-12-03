using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>
/// 0.1.38 T4: state-dump contract — allowlisted metadata, redaction, and
/// idempotent trigger. Serialized with other DebugLog-mutating tests.
/// </summary>
[Collection("DebugLog")]
public sealed class DumpAndExitServiceTests : IDisposable
{
    /// <summary>Restores the process-wide DebugLog hub after each test.</summary>
    public void Dispose() => DebugLog.Reset();

    /// <summary>Dump includes metadata and never leaks secrets or agent pipe paths.</summary>
    [Fact]
    public void WriteDump_IncludesMetadataAndRedactsSecrets()
    {
        const string secret = "UniqueSecret-5f3a9c";
        DebugLog.Emit(DiagnosticLevel.Basic, $"prompt password={secret}");
        DebugLog.Emit(DiagnosticLevel.Basic, "agent pipe \\\\.\\pipe\\openssh-ssh-agent");

        var dir = Path.Combine(Path.GetTempPath(), "lsc-dump-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = DumpAndExitService.WriteDump("watchdog", dir, "connecting to rig");
            var text = File.ReadAllText(path);

            Assert.Contains("reason=watchdog", text);
            Assert.Contains("stage=connecting to rig", text);
            Assert.Contains("version=", text);
            Assert.Contains("rid=", text);
            Assert.Contains("--- DebugLog tail", text);
            Assert.DoesNotContain(secret, text);
            Assert.DoesNotContain("openssh-ssh-agent", text);
            Assert.Contains("<redacted>", text);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); }
            catch (IOException) { /* Best-effort temp cleanup. */ }
        }
    }

    /// <summary>Trigger records the request once even when signalled repeatedly.</summary>
    [Fact]
    public void Trigger_SetsFlagOnce()
    {
        using var service = new DumpAndExitService(() => "unit-stage");
        Assert.False(service.Triggered);
        service.Trigger("watchdog");
        service.Trigger("signal");
        Assert.True(service.Triggered);
    }
}
