namespace CsSshClient.Core.Services;

/// <summary>
/// Helpers for restricting diagnostics file permissions and validating safe local paths.
/// </summary>
internal static class DiagnosticsFileSecurity
{
    /// <summary>
    /// Windows reserved device names that must not be used as path segments.
    /// </summary>
    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "COM\u00B9", "COM\u00B2", "COM\u00B3",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        "LPT\u00B9", "LPT\u00B2", "LPT\u00B3",
    };

    /// <summary>
    /// Best-effort restricts a diagnostics file or directory to the current owner on Unix-like systems.
    /// </summary>
    /// <param name="path">Target file or directory path.</param>
    /// <param name="isDirectory"><c>true</c> for a directory; otherwise <c>false</c>.</param>
    public static void TryRestrictToOwner(string path, bool isDirectory)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            if (isDirectory)
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            else
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // Best effort: unsupported FS/platform must not break diagnostics.
        }
    }

    /// <summary>
    /// Normalizes a local path and rejects obvious unsafe forms (0.2.17 T4/F-003).
    /// Not a full TOCTOU-proof containment primitive; callers must still use
    /// allowlisted roots/min-depth/ownership evidence for destructive operations.
    /// </summary>
    internal static string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path.Contains('\0', StringComparison.Ordinal))
            throw new ArgumentException("Path contains NUL.", nameof(path));

        var full = Path.GetFullPath(path);

        if (OperatingSystem.IsWindows())
        {
            if (full.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                full.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                throw new ArgumentException("Device/extended path prefix is not allowed.", nameof(path));
            }

            var segments = full.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (var i = 0; i < segments.Length; i++)
            {
                var seg = segments[i];
                if (string.IsNullOrEmpty(seg)) continue;
                if (i == 0 && seg.Length == 2 && seg[1] == ':') continue; // drive root (C:)

                // Reject alternate data streams (file.txt:stream) but not drive colon.
                if (seg.Contains(':', StringComparison.Ordinal))
                    throw new ArgumentException("Alternate data stream or invalid colon in path segment.", nameof(path));

                var name = seg.TrimEnd(' ', '.');
                var dot = name.IndexOf('.', StringComparison.Ordinal);
                if (dot >= 0) name = name[..dot];
                if (ReservedWindowsNames.Contains(name))
                    throw new ArgumentException("Reserved device name in path.", nameof(path));
            }
        }

        return full;
    }
}
