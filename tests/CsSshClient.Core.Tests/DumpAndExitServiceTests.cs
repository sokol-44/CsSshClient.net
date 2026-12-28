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

    /// <summary>0.1.40 T3: synchronous writer returns an existing, informative dump.</summary>
    [Fact]
    public void TriggerAndWriteNow_WritesSynchronouslyWithCrashBlock()
    {
        var dir = NewTempDirectory();
        try
        {
            DebugLog.Emit(DiagnosticLevel.Basic, "pre-crash-marker-0a7f");
            var report = CrashReport.Capture(new InvalidOperationException("boom-message-0a7f"), isTerminating: false);

            var path = DumpAndExitService.TriggerAndWriteNow("ui", "stage-x", report, dir, TextWriter.Null);

            Assert.True(File.Exists(path));
            var text = File.ReadAllText(path);
            Assert.Contains("crash_type=System.InvalidOperationException", text);
            Assert.Contains("crash_message=boom-message-0a7f", text);
            Assert.Contains("crash_terminating=False", text);
            Assert.Contains("crash_threadpool=", text);
            Assert.Contains("--- exception ---", text);
            Assert.Contains("--- captured stack ---", text);
            Assert.Contains("stage=stage-x", text);
            Assert.Contains("uptime_s=", text);
            Assert.Contains("working_set_mb=", text);
            Assert.Contains("command_line=", text);
            Assert.Contains("--- DebugLog tail (last 1000) ---", text);
            Assert.Contains("pre-crash-marker-0a7f", text);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>0.1.40 T3: aggregate keeps every inner failure; null report omits the crash block.</summary>
    [Fact]
    public void CrashReport_AggregateAndNullReport()
    {
        var aggregate = new AggregateException(
            new IOException("first-failure-0a7f"),
            new TimeoutException("second-failure-0a7f"));
        var report = CrashReport.Capture(aggregate, isTerminating: true);

        Assert.Equal("System.IO.IOException", report.ExceptionType);
        Assert.Contains("first-failure-0a7f", report.Message);
        Assert.Contains("second-failure-0a7f", report.Message);
        Assert.Contains("first-failure-0a7f", report.FullText);
        Assert.Contains("second-failure-0a7f", report.FullText);
        Assert.True(report.IsTerminating);
        Assert.False(string.IsNullOrEmpty(report.Apartment));

        var dir = NewTempDirectory();
        try
        {
            var withoutReport = DumpAndExitService.WriteDump("watchdog", dir, "stage-only");
            Assert.DoesNotContain("crash_type=", File.ReadAllText(withoutReport));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>0.1.40 T3: secrets are redacted while identity paths stay readable.</summary>
    [Fact]
    public void Redaction_SecretsAndUserInfo()
    {
        const string secret = "UniqueSecret-40c1";
        const string urlPassword = "url-secret-40c1";
        DebugLog.Emit(DiagnosticLevel.Basic, $"prompt passphrase={secret}");
        var report = CrashReport.Capture(
            new InvalidOperationException($"failed for https://alice:{urlPassword}@example.test/path"), false);

        var dir = NewTempDirectory();
        try
        {
            var path = DumpAndExitService.TriggerAndWriteNow("crash", "stage", report, dir, TextWriter.Null);
            var text = File.ReadAllText(path);
            Assert.DoesNotContain(secret, text);
            Assert.DoesNotContain(urlPassword, text);
            Assert.Contains("passphrase=<redacted>", text);
            Assert.Contains("https://<redacted>@example.test", text);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>0.1.40 T3: dump-latest.txt tracks the newest dump byte-for-byte.</summary>
    [Fact]
    public void TriggerAndWriteNow_RefreshesLatest()
    {
        var dir = NewTempDirectory();
        try
        {
            var first = DumpAndExitService.TriggerAndWriteNow("ui", "one", directory: dir, console: TextWriter.Null);
            var second = DumpAndExitService.TriggerAndWriteNow("bg", "two", directory: dir, console: TextWriter.Null);

            Assert.NotEqual(first, second);
            var latest = Path.Combine(dir, "dump-latest.txt");
            Assert.True(File.Exists(latest));
            Assert.Equal(File.ReadAllText(second), File.ReadAllText(latest));
            Assert.DoesNotContain("stage=one", File.ReadAllText(latest));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>0.1.40 T3: default directory is repo-local when running inside the checkout.</summary>
    [Fact]
    public void DefaultDumpDirectory_IsRepoLocalInCheckout()
    {
        var directory = DumpAndExitService.DefaultDumpDirectory();
        Assert.True(Directory.Exists(directory));
        Assert.EndsWith(Path.Combine("tools", ".dumps"), directory, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Unique temp directory for dump tests.</summary>
    private static string NewTempDirectory()
        => Path.Combine(Path.GetTempPath(), "lsc-dump-test-" + Guid.NewGuid().ToString("N"));

    /// <summary>0.2.12/1206: dump files and dirs must be owner-only on Unix.</summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    [System.Runtime.Versioning.SupportedOSPlatform("macos")]
    [System.Runtime.Versioning.SupportedOSPlatform("freebsd")]
    public void WriteDump_RestrictsUnixPermissions()
    {
        if (OperatingSystem.IsWindows()) return;

        var dir = NewTempDirectory();
        try
        {
            var path = DumpAndExitService.TriggerAndWriteNow("signal", "perm-check", directory: dir, console: TextWriter.Null);
            var latest = Path.Combine(dir, "dump-latest.txt");
            Assert.True(File.Exists(path));
            Assert.True(File.Exists(latest));

            AssertUnixMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            AssertUnixMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            AssertUnixMode(latest, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    /// <summary>Assert Unix Mode.</summary>
    /// <param name="path">The path.</param>
    /// <param name="expected">The expected.</param>
    private static void AssertUnixMode(string path, UnixFileMode expected)
    {
#pragma warning disable CA1416 // Guarded by OS check in caller; attributes declare Unix support.
        var actual = File.GetUnixFileMode(path);
#pragma warning restore CA1416
        // Exact check on permission bits (ignore setuid/setgid/sticky which aren't expected).
        var permissionMask = (UnixFileMode)0x1FF;
        Assert.Equal(expected & permissionMask, actual & permissionMask);
    }

    /// <summary>Best-effort temp cleanup (files may still be open on Windows).</summary>
    private static void Cleanup(string directory)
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
