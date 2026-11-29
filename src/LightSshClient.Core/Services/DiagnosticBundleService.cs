using System.IO;
using System.IO.Compression;

namespace LightSshClient.Core.Services;

/// <summary>
/// Builds a diagnostic zip bundle (0.1.16) from caller-supplied entries.
/// Secrets are excluded by construction (caller controls contents).
/// </summary>
public static class DiagnosticBundleService
{
    /// <summary>Writes a zip at <paramref name="path"/> with the given entries.</summary>
    public static void Create(string path, IEnumerable<(string Name, string Content)> entries)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            var entry = zip.CreateEntry(name);
            using var w = new StreamWriter(entry.Open());
            w.Write(content);
        }
    }
}