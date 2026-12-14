namespace CsSshClient.Core.Services;

/// <summary>
/// Startup retention/prune for logs and dump artifacts (0.2.6). Best-effort, never throws.
/// </summary>
public static class DiagnosticsRetention
{
    public static void PruneOnStartup(DiagnosticsResolvedConfig resolved, DateTimeOffset nowUtc)
    {
        try { PruneLogs(resolved, nowUtc); } catch (Exception ex) { DebugLog.Emit(DiagnosticLevel.Basic, $"retention: logs prune failed ({ex.GetType().Name})"); }
        try { PruneDumps(resolved, nowUtc); } catch (Exception ex) { DebugLog.Emit(DiagnosticLevel.Basic, $"retention: dumps prune failed ({ex.GetType().Name})"); }
    }

    public static void PruneLogs(DiagnosticsResolvedConfig resolved, DateTimeOffset nowUtc)
    {
        PruneDirectory(resolved.LogDirectory, "session-*.log", resolved.Config.LogRetentionDays, resolved.Config.LogMaxFiles, resolved.Config.LogMaxTotalBytes, nowUtc);
    }

    public static void PruneDumps(DiagnosticsResolvedConfig resolved, DateTimeOffset nowUtc)
    {
        // Text dumps.
        PruneDirectory(resolved.DumpDirectory, "dump-*.txt", resolved.Config.DumpTextRetentionDays, resolved.Config.DumpTextMaxFiles, long.MaxValue, nowUtc, keepNames: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "dump-latest.txt" });
        // Native dumps (opt-in export only, but still retained).
        PruneDirectory(resolved.DumpDirectory, "*.dmp", resolved.Config.NativeDumpRetentionDays, resolved.Config.NativeDumpMaxFiles, long.MaxValue, nowUtc);
        PruneDirectory(resolved.DumpDirectory, "coredump*", resolved.Config.NativeDumpRetentionDays, resolved.Config.NativeDumpMaxFiles, long.MaxValue, nowUtc);
    }

    internal static void PruneDirectory(string directory, string pattern, int retentionDays, int maxFiles, long maxTotalBytes, DateTimeOffset nowUtc, HashSet<string>? keepNames = null)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return;
        var files = new DirectoryInfo(directory)
            .GetFiles(pattern)
            .Where(f => keepNames?.Contains(f.Name) != true)
            .Select(f => new FileInfoSnapshot(f.FullName, f.Name, SafeLength(f), SafeUtc(f), IsActiveLogFile(f)))
            .OrderByDescending(f => f.LastWriteUtc)
            .ToList();

        var cutoff = retentionDays > 0 ? nowUtc - TimeSpan.FromDays(retentionDays) : (DateTimeOffset?)null;
        var kept = new List<FileInfoSnapshot>();
        long total = 0;
        foreach (var file in files)
        {
            var tooOld = cutoff.HasValue && file.LastWriteUtc < cutoff.Value && (nowUtc - file.LastWriteUtc).TotalDays < 36500; // ignore clock-skew negative/garbage ages safely
            var tooMany = kept.Count >= Math.Max(1, maxFiles);
            var tooBig = maxTotalBytes < long.MaxValue && (total + file.Length) > maxTotalBytes && kept.Count > 0;
            if ((tooOld || tooMany || tooBig) && !file.IsActive)
            {
                TryDelete(file.FullName);
                continue;
            }
            kept.Add(file);
            total += file.Length;
        }
    }

    private static bool IsActiveLogFile(FileInfo file)
    {
        try
        {
            var current = LogFileSink.Current;
            if (current is null) return false;
            return string.Equals(Path.GetFullPath(file.FullName), Path.GetFullPath(current.Path), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static long SafeLength(FileInfo f) { try { f.Refresh(); return f.Exists ? f.Length : 0; } catch { return 0; } }
    private static DateTimeOffset SafeUtc(FileInfo f)
    {
        try { f.Refresh(); return f.Exists ? new DateTimeOffset(f.LastWriteTimeUtc) : DateTimeOffset.MinValue; }
        catch { return DateTimeOffset.MinValue; }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { /* best effort */ }
    }

    private sealed record FileInfoSnapshot(string FullName, string Name, long Length, DateTimeOffset LastWriteUtc, bool IsActive);
}
