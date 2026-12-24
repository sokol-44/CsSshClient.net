using System.Text.Json;

namespace CsSshClient.Core.Services;

/// <summary>
/// Loads diagnostics config with resolved precedence (0.2.6):
/// CLI args > env vars > tools-config.local.json > context config > built-in safe defaults.
/// Context config: dev/repo => tools/tools-config.json; production => %LOCALAPPDATA%/CsSshClient/tools-config.json.
/// </summary>
public static class DiagnosticsConfigLoader
{
    public const string WindowsEventName = DumpAndExitService.WindowsEventName;

    public static DiagnosticsResolvedConfig Load(DiagnosticsConfigOverrides? overrides = null, string? baseDirectory = null)
    {
        overrides ??= new DiagnosticsConfigOverrides();
        var baseDir = baseDirectory ?? AppContext.BaseDirectory;
        var repoRoot = FindRepoRoot(baseDir);
        var isDevRepo = repoRoot is not null;

        var contextConfigPath = isDevRepo
            ? Path.Combine(repoRoot!, "tools", "tools-config.json")
            : GetProductionConfigPath();
        var localConfigPath = isDevRepo
            ? Path.Combine(repoRoot!, "tools", "tools-config.local.json")
            : null;

        DiagnosticsConfig config = DiagnosticsConfig.Default;
        config = MergeFile(config, contextConfigPath);
        if (localConfigPath is not null)
            config = MergeFile(config, localConfigPath);
        config = ApplyEnvironment(config);
        config = ApplyOverrides(config, overrides);
        config = config.Normalized();

        var dumpDir = ResolveDumpDirectory(config, overrides, repoRoot);
        var logDir = ResolveLogDirectory(config, overrides, repoRoot, dumpDir);

        return new DiagnosticsResolvedConfig(
            config,
            logDir,
            dumpDir,
            isDevRepo,
            repoRoot,
            contextConfigPath,
            localConfigPath);
    }

    public static string? FindRepoRoot(string? startDirectory = null)
    {
        try
        {
            var dir = new DirectoryInfo(startDirectory ?? AppContext.BaseDirectory);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx")))
                    return dir.FullName;
                dir = dir.Parent;
            }
        }
        catch
        {
            // Best effort.
        }
        return null;
    }

    public static string GetProductionConfigPath()
    {
        return Path.Combine(GetOsUserStateRoot(), "tools-config.json");
    }

    public static string GetOsUserStateRoot()
    {
        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
                return Path.Combine(localAppData, "CsSshClient");
        }

        var stateHome = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        if (!string.IsNullOrWhiteSpace(stateHome))
            return Path.Combine(stateHome, "CsSshClient");

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
        {
            if (OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst())
                return Path.Combine(home, "Library", "Application Support", "CsSshClient");
            return Path.Combine(home, ".local", "state", "CsSshClient");
        }

        return Path.Combine(Path.GetTempPath(), "CsSshClient");
    }

    public static string GetOsUserStateDumpDirectory() => Path.Combine(GetOsUserStateRoot(), "dumps");
    public static string GetOsUserStateLogDirectory() => Path.Combine(GetOsUserStateRoot(), "logs");

    private static DiagnosticsConfig MergeFile(DiagnosticsConfig current, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return current;
        try
        {
            var json = File.ReadAllText(path);
            var doc = JsonSerializer.Deserialize<ToolsConfigDocument>(json, JsonOptions);
            if (doc?.Diagnostics is null) return current;
            return current.WithOverrides(doc.Diagnostics.ToConfig());
        }
        catch
        {
            // Config is best-effort; bad file must not block startup.
            return current;
        }
    }

    private static DiagnosticsConfig ApplyEnvironment(DiagnosticsConfig current)
    {
        var logDir = Environment.GetEnvironmentVariable("CSSH_DIAGNOSTICS_LOG_DIR");
        var dumpDir = Environment.GetEnvironmentVariable("CSSH_DIAGNOSTICS_DUMP_DIR");
        var mode = Environment.GetEnvironmentVariable("CSSH_CRASH_DUMP_MODE");
        var watchdog = Environment.GetEnvironmentVariable("CSSH_WATCHDOG_TIMEOUT_SECONDS");
        var ring = Environment.GetEnvironmentVariable("CSSH_DIAGNOSTICS_RING_BUFFER_LINES");

        return current.WithOverrides(new DiagnosticsConfig
        {
            LogDirectory = logDir,
            DumpDirectory = dumpDir,
            CrashDumpMode = mode ?? "off",
            WatchdogTimeoutSeconds = int.TryParse(watchdog, out var w) ? w : 0,
            RingBufferLines = int.TryParse(ring, out var r) ? r : 0,
        });
    }

    private static DiagnosticsConfig ApplyOverrides(DiagnosticsConfig current, DiagnosticsConfigOverrides overrides)
    {
        return current.WithOverrides(new DiagnosticsConfig
        {
            LogDirectory = overrides.LogDirectory,
            DumpDirectory = overrides.DumpDirectory,
            CrashDumpMode = overrides.CrashDumpMode ?? "off",
            WatchdogTimeoutSeconds = overrides.WatchdogTimeoutSeconds ?? 0,
            ExportDefaultIncludeNativeDumps = overrides.ExportDefaultIncludeNativeDumps ?? false,
        });
    }

    private static string ResolveDumpDirectory(DiagnosticsConfig config, DiagnosticsConfigOverrides overrides, string? repoRoot)
    {
        // (a) config/override explicit value
        var explicitDir = FirstNonEmpty(overrides.DumpDirectory, config.DumpDirectory);
        if (!string.IsNullOrWhiteSpace(explicitDir))
            return EnsureDirectory(explicitDir!);

        // (b) dev/repo context: prefer tools/.dumps when repo root detected
        if (repoRoot is not null)
        {
            var dev = Path.Combine(repoRoot, "tools", ".dumps");
            return EnsureDirectory(dev);
        }

        // (c) OS user state fallback
        return EnsureDirectory(GetOsUserStateDumpDirectory());
    }

    private static string ResolveLogDirectory(DiagnosticsConfig config, DiagnosticsConfigOverrides overrides, string? repoRoot, string dumpDir)
    {
        var explicitDir = FirstNonEmpty(overrides.LogDirectory, config.LogDirectory);
        if (!string.IsNullOrWhiteSpace(explicitDir))
            return EnsureDirectory(explicitDir!);

        if (repoRoot is not null)
        {
            // Keep logs with dumps in dev context for discoverability.
            return EnsureDirectory(dumpDir);
        }

        return EnsureDirectory(GetOsUserStateLogDirectory());
    }

    private static string EnsureDirectory(string path)
    {
        var normalized = DiagnosticsFileSecurity.NormalizePath(path);
        Directory.CreateDirectory(normalized);
        DiagnosticsFileSecurity.TryRestrictToOwner(normalized, isDirectory: true);
        return normalized;
    }

    private static string? FirstNonEmpty(string? a, string? b) => !string.IsNullOrWhiteSpace(a) ? a : b;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}

public sealed record DiagnosticsConfigOverrides(
    string? LogDirectory = null,
    string? DumpDirectory = null,
    string? CrashDumpMode = null,
    int? WatchdogTimeoutSeconds = null,
    bool? ExportDefaultIncludeNativeDumps = null);

public sealed record DiagnosticsResolvedConfig(
    DiagnosticsConfig Config,
    string LogDirectory,
    string DumpDirectory,
    bool IsDevRepo,
    string? RepoRoot,
    string? ContextConfigPath,
    string? LocalConfigPath);
