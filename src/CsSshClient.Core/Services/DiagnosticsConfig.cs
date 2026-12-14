using System.Text.Json;
using System.Text.Json.Serialization;

namespace CsSshClient.Core.Services;

/// <summary>
/// Diagnostics configuration (0.2.6). Loaded from tools-config*.json / app config.
/// No secrets; paths/limits are configurable. BCL-only.
/// </summary>
public sealed class DiagnosticsConfig
{
    public const int DefaultLogMaxFileBytes = 2 * 1024 * 1024;
    public const int DefaultLogMaxFiles = 10;
    public const int DefaultLogMaxTotalBytes = 10 * 1024 * 1024;
    public const int DefaultLogRetentionDays = 7;
    public const int DefaultDumpTextMaxFiles = 10;
    public const int DefaultDumpTextRetentionDays = 7;
    public const int DefaultNativeDumpMaxFiles = 2;
    public const int DefaultNativeDumpRetentionDays = 3;
    public const int DefaultRingBufferLines = 1000;

    public string? LogDirectory { get; init; }
    public string? DumpDirectory { get; init; }
    public int LogMaxFileBytes { get; init; } = DefaultLogMaxFileBytes;
    public int LogMaxFiles { get; init; } = DefaultLogMaxFiles;
    public int LogMaxTotalBytes { get; init; } = DefaultLogMaxTotalBytes;
    public int LogRetentionDays { get; init; } = DefaultLogRetentionDays;
    public int DumpTextMaxFiles { get; init; } = DefaultDumpTextMaxFiles;
    public int DumpTextRetentionDays { get; init; } = DefaultDumpTextRetentionDays;
    public int NativeDumpMaxFiles { get; init; } = DefaultNativeDumpMaxFiles;
    public int NativeDumpRetentionDays { get; init; } = DefaultNativeDumpRetentionDays;
    public int RingBufferLines { get; init; } = DefaultRingBufferLines;
    public bool ExportDefaultIncludeNativeDumps { get; init; }
    public int WatchdogTimeoutSeconds { get; init; }
    /// <summary>off|managed|native|managed+native</summary>
    public string CrashDumpMode { get; init; } = "off";

    public static DiagnosticsConfig Default { get; } = new();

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

    public bool ManagedDumpEnabled => CrashDumpMode is "managed" or "managed+native";
    public bool NativeDumpEnabled => CrashDumpMode is "native" or "managed+native";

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

    private static string? NormalizePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Path.GetFullPath(Environment.ExpandEnvironmentVariables(value.Trim()));
    }

    private static int ClampPositive(int value, int fallback) => value > 0 ? value : fallback;
    private static int ClampNonNegative(int value, int fallback) => value >= 0 ? value : fallback;
    private static string? FirstNonEmpty(string? a, string? b) => !string.IsNullOrWhiteSpace(a) ? a : b;
}

public sealed class ToolsConfigDocument
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("tools")]
    public Dictionary<string, JsonElement>? Tools { get; set; }

    [JsonPropertyName("diagnostics")]
    public DiagnosticsConfigDto? Diagnostics { get; set; }
}

public sealed class DiagnosticsConfigDto
{
    [JsonPropertyName("logDirectory")] public string? LogDirectory { get; set; }
    [JsonPropertyName("dumpDirectory")] public string? DumpDirectory { get; set; }
    [JsonPropertyName("logMaxFileBytes")] public int? LogMaxFileBytes { get; set; }
    [JsonPropertyName("logMaxFiles")] public int? LogMaxFiles { get; set; }
    [JsonPropertyName("logMaxTotalBytes")] public int? LogMaxTotalBytes { get; set; }
    [JsonPropertyName("logRetentionDays")] public int? LogRetentionDays { get; set; }
    [JsonPropertyName("dumpTextMaxFiles")] public int? DumpTextMaxFiles { get; set; }
    [JsonPropertyName("dumpTextRetentionDays")] public int? DumpTextRetentionDays { get; set; }
    [JsonPropertyName("nativeDumpMaxFiles")] public int? NativeDumpMaxFiles { get; set; }
    [JsonPropertyName("nativeDumpRetentionDays")] public int? NativeDumpRetentionDays { get; set; }
    [JsonPropertyName("ringBufferLines")] public int? RingBufferLines { get; set; }
    [JsonPropertyName("exportDefaultIncludeNativeDumps")] public bool? ExportDefaultIncludeNativeDumps { get; set; }
    [JsonPropertyName("watchdogTimeoutSeconds")] public int? WatchdogTimeoutSeconds { get; set; }
    [JsonPropertyName("crashDumpMode")] public string? CrashDumpMode { get; set; }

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
