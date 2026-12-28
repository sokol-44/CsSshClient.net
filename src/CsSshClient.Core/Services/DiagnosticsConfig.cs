using System.Text.Json;
using System.Text.Json.Serialization;

namespace CsSshClient.Core.Services;

/// <summary>
/// Diagnostics configuration (0.2.6). Loaded from tools-config*.json / app config.
/// No secrets; paths/limits are configurable. BCL-only.
/// </summary>
public sealed class DiagnosticsConfig
{
    /// <summary>Default maximum log file size in bytes.</summary>
    public const int DefaultLogMaxFileBytes = 2 * 1024 * 1024;
    /// <summary>Default maximum number of log files.</summary>
    public const int DefaultLogMaxFiles = 10;
    /// <summary>Default maximum total log size in bytes.</summary>
    public const int DefaultLogMaxTotalBytes = 10 * 1024 * 1024;
    /// <summary>Default log retention period in days.</summary>
    public const int DefaultLogRetentionDays = 7;
    /// <summary>Default maximum number of text dump files.</summary>
    public const int DefaultDumpTextMaxFiles = 10;
    /// <summary>Default text dump retention period in days.</summary>
    public const int DefaultDumpTextRetentionDays = 7;
    /// <summary>Default maximum number of native dump files.</summary>
    public const int DefaultNativeDumpMaxFiles = 2;
    /// <summary>Default native dump retention period in days.</summary>
    public const int DefaultNativeDumpRetentionDays = 3;
    /// <summary>Default in-memory ring buffer line capacity.</summary>
    public const int DefaultRingBufferLines = 1000;

    /// <summary>Gets or sets the log directory path.</summary>
    public string? LogDirectory { get; init; }
    /// <summary>Gets or sets the dump directory path.</summary>
    public string? DumpDirectory { get; init; }
    /// <summary>Gets or sets the maximum size of a single log file in bytes.</summary>
    public int LogMaxFileBytes { get; init; } = DefaultLogMaxFileBytes;
    /// <summary>Gets or sets the maximum number of log files to retain.</summary>
    public int LogMaxFiles { get; init; } = DefaultLogMaxFiles;
    /// <summary>Gets or sets the maximum total log size in bytes.</summary>
    public int LogMaxTotalBytes { get; init; } = DefaultLogMaxTotalBytes;
    /// <summary>Gets or sets the log retention period in days.</summary>
    public int LogRetentionDays { get; init; } = DefaultLogRetentionDays;
    /// <summary>Gets or sets the maximum number of text dump files to retain.</summary>
    public int DumpTextMaxFiles { get; init; } = DefaultDumpTextMaxFiles;
    /// <summary>Gets or sets the text dump retention period in days.</summary>
    public int DumpTextRetentionDays { get; init; } = DefaultDumpTextRetentionDays;
    /// <summary>Gets or sets the maximum number of native dump files to retain.</summary>
    public int NativeDumpMaxFiles { get; init; } = DefaultNativeDumpMaxFiles;
    /// <summary>Gets or sets the native dump retention period in days.</summary>
    public int NativeDumpRetentionDays { get; init; } = DefaultNativeDumpRetentionDays;
    /// <summary>Gets or sets the in-memory ring buffer line capacity.</summary>
    public int RingBufferLines { get; init; } = DefaultRingBufferLines;
    /// <summary>Gets or sets a value indicating whether bundle export includes native dumps by default.</summary>
    public bool ExportDefaultIncludeNativeDumps { get; init; }
    /// <summary>Gets or sets the watchdog timeout in seconds.</summary>
    public int WatchdogTimeoutSeconds { get; init; }
    /// <summary>Gets or sets crash dump mode (<c>off</c>, <c>managed</c>, <c>native</c>, or <c>managed+native</c>).</summary>
    public string CrashDumpMode { get; init; } = "off";

    /// <summary>Gets the default diagnostics configuration.</summary>
    public static DiagnosticsConfig Default { get; } = new();

    /// <summary>
    /// Returns a normalized copy with validated paths, limits, and crash-dump mode.
    /// </summary>
    /// <returns>A normalized diagnostics configuration.</returns>
    public DiagnosticsConfig Normalized()
    {
        return new DiagnosticsConfig
        {
            LogDirectory = NormalizePath(LogDirectory),
            DumpDirectory = NormalizePath(DumpDirectory),
            LogMaxFileBytes = ClampPositive(LogMaxFileBytes, DefaultLogMaxFileBytes),
            LogMaxFiles = ClampPositive(LogMaxFiles, DefaultLogMaxFiles),
            LogMaxTotalBytes = ClampPositive(LogMaxTotalBytes, DefaultLogMaxTotalBytes),
            LogRetentionDays = ClampNonNegative(LogRetentionDays, DefaultLogRetentionDays),
            DumpTextMaxFiles = ClampPositive(DumpTextMaxFiles, DefaultDumpTextMaxFiles),
            DumpTextRetentionDays = ClampNonNegative(DumpTextRetentionDays, DefaultDumpTextRetentionDays),
            NativeDumpMaxFiles = ClampPositive(NativeDumpMaxFiles, DefaultNativeDumpMaxFiles),
            NativeDumpRetentionDays = ClampNonNegative(NativeDumpRetentionDays, DefaultNativeDumpRetentionDays),
            RingBufferLines = ClampPositive(RingBufferLines, DefaultRingBufferLines),
            ExportDefaultIncludeNativeDumps = ExportDefaultIncludeNativeDumps,
            WatchdogTimeoutSeconds = Math.Clamp(WatchdogTimeoutSeconds, 0, 3600),
            CrashDumpMode = NormalizeCrashDumpMode(CrashDumpMode),
        };
    }

    /// <summary>Normalize Crash Dump Mode.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    public static string NormalizeCrashDumpMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "off";
        var v = value.Trim().ToLowerInvariant();
        return v switch
        {
            "off" => "off",
            "managed" => "managed",
            "native" => "native",
            "managed+native" or "native+managed" or "managed,native" or "both" => "managed+native",
            _ => "off"
        };
    }

    /// <summary>Gets a value indicating whether managed dump capture is enabled.</summary>
    public bool ManagedDumpEnabled => CrashDumpMode is "managed" or "managed+native";
    /// <summary>Gets a value indicating whether native dump capture is enabled.</summary>
    public bool NativeDumpEnabled => CrashDumpMode is "native" or "managed+native";

    /// <summary>With Overrides.</summary>
    /// <param name="overlay">The overlay.</param>
    /// <returns>The result.</returns>
    public DiagnosticsConfig WithOverrides(DiagnosticsConfig? overlay)
    {
        if (overlay is null) return this;
        return new DiagnosticsConfig
        {
            LogDirectory = FirstNonEmpty(overlay.LogDirectory, LogDirectory),
            DumpDirectory = FirstNonEmpty(overlay.DumpDirectory, DumpDirectory),
            LogMaxFileBytes = overlay.LogMaxFileBytes > 0 ? overlay.LogMaxFileBytes : LogMaxFileBytes,
            LogMaxFiles = overlay.LogMaxFiles > 0 ? overlay.LogMaxFiles : LogMaxFiles,
            LogMaxTotalBytes = overlay.LogMaxTotalBytes > 0 ? overlay.LogMaxTotalBytes : LogMaxTotalBytes,
            LogRetentionDays = overlay.LogRetentionDays >= 0 ? overlay.LogRetentionDays : LogRetentionDays,
            DumpTextMaxFiles = overlay.DumpTextMaxFiles > 0 ? overlay.DumpTextMaxFiles : DumpTextMaxFiles,
            DumpTextRetentionDays = overlay.DumpTextRetentionDays >= 0 ? overlay.DumpTextRetentionDays : DumpTextRetentionDays,
            NativeDumpMaxFiles = overlay.NativeDumpMaxFiles > 0 ? overlay.NativeDumpMaxFiles : NativeDumpMaxFiles,
            NativeDumpRetentionDays = overlay.NativeDumpRetentionDays >= 0 ? overlay.NativeDumpRetentionDays : NativeDumpRetentionDays,
            RingBufferLines = overlay.RingBufferLines > 0 ? overlay.RingBufferLines : RingBufferLines,
            ExportDefaultIncludeNativeDumps = overlay.ExportDefaultIncludeNativeDumps || ExportDefaultIncludeNativeDumps,
            WatchdogTimeoutSeconds = overlay.WatchdogTimeoutSeconds > 0 ? overlay.WatchdogTimeoutSeconds : WatchdogTimeoutSeconds,
            CrashDumpMode = NormalizeCrashDumpMode(FirstNonEmpty(overlay.CrashDumpMode, CrashDumpMode)),
        }.Normalized();
    }

    /// <summary>Normalize Path.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    private static string? NormalizePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(value.Trim()));
    }

    /// <summary>Clamp Positive.</summary>
    /// <param name="value">The value.</param>
    /// <param name="fallback">The fallback.</param>
    /// <returns>The result.</returns>
    private static int ClampPositive(int value, int fallback) => value > 0 ? value : fallback;
    /// <summary>Clamp Non Negative.</summary>
    /// <param name="value">The value.</param>
    /// <param name="fallback">The fallback.</param>
    /// <returns>The result.</returns>
    private static int ClampNonNegative(int value, int fallback) => value >= 0 ? value : fallback;
    /// <summary>First Non Empty.</summary>
    /// <param name="a">The a.</param>
    /// <param name="b">The b.</param>
    /// <returns>The result.</returns>
    private static string? FirstNonEmpty(string? a, string? b) => !string.IsNullOrWhiteSpace(a) ? a : b;
}

/// <summary>Tools Config Document.</summary>
public sealed class ToolsConfigDocument
{
    /// <summary>Gets or sets the configuration schema version.</summary>
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    /// <summary>Gets or sets tool-specific configuration sections.</summary>
    [JsonPropertyName("tools")]
    public Dictionary<string, JsonElement>? Tools { get; set; }

    /// <summary>Gets or sets diagnostics configuration.</summary>
    [JsonPropertyName("diagnostics")]
    public DiagnosticsConfigDto? Diagnostics { get; set; }
}

/// <summary>Diagnostics Config Dto.</summary>
public sealed class DiagnosticsConfigDto
{
    /// <summary>Gets or sets the log directory path.</summary>
    [JsonPropertyName("logDirectory")] public string? LogDirectory { get; set; }
    /// <summary>Gets or sets the dump directory path.</summary>
    [JsonPropertyName("dumpDirectory")] public string? DumpDirectory { get; set; }
    /// <summary>Gets or sets the maximum log file size in bytes.</summary>
    [JsonPropertyName("logMaxFileBytes")] public int? LogMaxFileBytes { get; set; }
    /// <summary>Gets or sets the maximum number of log files.</summary>
    [JsonPropertyName("logMaxFiles")] public int? LogMaxFiles { get; set; }
    /// <summary>Gets or sets the maximum total log size in bytes.</summary>
    [JsonPropertyName("logMaxTotalBytes")] public int? LogMaxTotalBytes { get; set; }
    /// <summary>Gets or sets the log retention period in days.</summary>
    [JsonPropertyName("logRetentionDays")] public int? LogRetentionDays { get; set; }
    /// <summary>Gets or sets the maximum number of text dump files.</summary>
    [JsonPropertyName("dumpTextMaxFiles")] public int? DumpTextMaxFiles { get; set; }
    /// <summary>Gets or sets the text dump retention period in days.</summary>
    [JsonPropertyName("dumpTextRetentionDays")] public int? DumpTextRetentionDays { get; set; }
    /// <summary>Gets or sets the maximum number of native dump files.</summary>
    [JsonPropertyName("nativeDumpMaxFiles")] public int? NativeDumpMaxFiles { get; set; }
    /// <summary>Gets or sets the native dump retention period in days.</summary>
    [JsonPropertyName("nativeDumpRetentionDays")] public int? NativeDumpRetentionDays { get; set; }
    /// <summary>Gets or sets the ring buffer line capacity.</summary>
    [JsonPropertyName("ringBufferLines")] public int? RingBufferLines { get; set; }
    /// <summary>Gets or sets whether native dumps are included in exports by default.</summary>
    [JsonPropertyName("exportDefaultIncludeNativeDumps")] public bool? ExportDefaultIncludeNativeDumps { get; set; }
    /// <summary>Gets or sets the watchdog timeout in seconds.</summary>
    [JsonPropertyName("watchdogTimeoutSeconds")] public int? WatchdogTimeoutSeconds { get; set; }
    /// <summary>Gets or sets the crash dump mode.</summary>
    [JsonPropertyName("crashDumpMode")] public string? CrashDumpMode { get; set; }

    /// <summary>To Config.</summary>
    /// <returns>The result.</returns>
    public DiagnosticsConfig ToConfig()
    {
        return new DiagnosticsConfig
        {
            LogDirectory = LogDirectory,
            DumpDirectory = DumpDirectory,
            LogMaxFileBytes = LogMaxFileBytes ?? 0,
            LogMaxFiles = LogMaxFiles ?? 0,
            LogMaxTotalBytes = LogMaxTotalBytes ?? 0,
            LogRetentionDays = LogRetentionDays ?? -1,
            DumpTextMaxFiles = DumpTextMaxFiles ?? 0,
            DumpTextRetentionDays = DumpTextRetentionDays ?? -1,
            NativeDumpMaxFiles = NativeDumpMaxFiles ?? 0,
            NativeDumpRetentionDays = NativeDumpRetentionDays ?? -1,
            RingBufferLines = RingBufferLines ?? 0,
            ExportDefaultIncludeNativeDumps = ExportDefaultIncludeNativeDumps ?? false,
            WatchdogTimeoutSeconds = WatchdogTimeoutSeconds ?? 0,
            CrashDumpMode = CrashDumpMode ?? "off",
        };
    }
}
