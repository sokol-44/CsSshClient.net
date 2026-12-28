namespace CsSshClient.Core.Services;

/// <summary>
/// Best-effort crash/native-dump readiness report (0.2.6). Safe/public info only.
/// </summary>
public static class DiagnosticsReadiness
{
    /// <summary>
    /// Evaluates diagnostics/crash-dump readiness for the current configuration and platform.
    /// </summary>
    /// <param name="config">Resolved diagnostics configuration.</param>
    /// <returns>Anonymous snapshot object with readiness fields (safe for display/export).</returns>
    public static object Evaluate(DiagnosticsConfig config)
    {
        var managed = config.ManagedDumpEnabled;
        var native = config.NativeDumpEnabled;
        return new
        {
            managedDump = managed ? "enabled (ClrMD text dump on fatal path)" : "disabled",
            nativeDump = native ? DescribeNativeReadiness() : "disabled",
            watchdog = config.WatchdogTimeoutSeconds > 0 ? $"enabled ({config.WatchdogTimeoutSeconds}s)" : "disabled",
            platform = Environment.OSVersion.Platform.ToString(),
            notes = GetNotes(config)
        };
    }

    /// <summary>
    /// Describes native dump readiness based on platform and environment hints.
    /// </summary>
    /// <returns>Human-readable readiness description.</returns>
    private static string DescribeNativeReadiness()
    {
        if (OperatingSystem.IsWindows())
        {
            var procdump = Environment.GetEnvironmentVariable("CSSH_PROCDUMP_PATH");
            return string.IsNullOrWhiteSpace(procdump)
                ? "enabled in config; external tool required (configure WER LocalDumps or procdump; see docs/usage.md)"
                : "enabled in config; CSSH_PROCDUMP_PATH is set";
        }
        // Linux/macOS: createdump env guidance
        var createdump = Environment.GetEnvironmentVariable("COMPlus_DbgEnableElfDump");
        var dumpDiag = Environment.GetEnvironmentVariable("DOTNET_DbgEnableElfDump");
        if (createdump == "1" || dumpDiag == "1")
            return "enabled in config; createdump ELF dump env appears set";
        return "enabled in config; external setup required (set DOTNET_DbgEnableElfDump=1 / COMPlus_DbgEnableElfDump=1 or use createdump; see docs/usage.md)";
    }

    /// <summary>
    /// Builds user-facing notes about diagnostics limitations and safety.
    /// </summary>
    /// <param name="config">Resolved diagnostics configuration.</param>
    /// <returns>Readiness notes.</returns>
    private static string[] GetNotes(DiagnosticsConfig config)
    {
        var notes = new List<string>();
        notes.Add("SSH.NET 2026.0.1 limits: packet/channel/rekey/keepalive-probe internals unavailable via safe public API.");
        if (config.NativeDumpEnabled)
            notes.Add("Native dumps may contain process-memory secrets; opt-in only and share only with trusted parties.");
        if (!config.ManagedDumpEnabled && !config.NativeDumpEnabled)
            notes.Add("Crash dump mode is off; only in-process ring/log diagnostics are active.");
        return notes.ToArray();
    }
}
