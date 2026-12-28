using System.Text;

namespace CsSshClient.Benchmarks;

/// <summary>
/// Shared byte payloads for the terminal suites. Plain/CSI/OSC streams are
/// generated in-memory (deterministic); crash payloads are the committed 0.1.5/0.1.7
/// fuzz reproducers under <c>tools/fuzz-findings/terminal/</c>, read verbatim so a
/// benchmark exercises the exact parsers that were fixed.
/// </summary>
public static class BenchmarkPayloads
{
    /// <summary>512 bytes of plain UTF-8 text — one bridge slice.</summary>
    public static readonly byte[] Plain512 = BuildPlain(512);

    /// <summary>8 KiB of plain UTF-8 text — 16 bridge slices at the production 512 B slice size.</summary>
    public static readonly byte[] Plain8K = BuildPlain(8 * 1024);

    /// <summary>8 KiB dominated by CSI SGR / cursor / OSC color sequences.</summary>
    public static readonly byte[] EscapeHeavy8K = BuildEscapeHeavy(8 * 1024);

    /// <summary>Committed fuzz crash reproducers, or an empty array when the dev artifacts are absent.</summary>
    public static readonly byte[][] CrashReplays = LoadCrashReplays();

    /// <summary>
    /// Builds a plain-text payload of the requested size.
    /// </summary>
    /// <param name="size">Payload size in bytes.</param>
    /// <returns>Generated payload bytes.</returns>
    private static byte[] BuildPlain(int size)
    {
        // Repeating lines keep allocation out of the measured path while still
        // forcing real glyph writes + line wraps in the engine.
        var line = Encoding.UTF8.GetBytes("lorem ipsum dolor sit amet consectetur adipiscing elit\r\n");
        var result = new byte[size];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = line[i % line.Length];
        }
        return result;
    }

    /// <summary>
    /// Builds an escape-heavy payload of the requested size.
    /// </summary>
    /// <param name="size">Payload size in bytes.</param>
    /// <returns>Generated payload bytes.</returns>
    private static byte[] BuildEscapeHeavy(int size)
    {
        // C# hex escapes are greedy: concatenate "\x1b" instead of writing "\x1b[...".
        var pattern = Encoding.UTF8.GetBytes("\x1b[38;5;196m\x1b[1;5H\x1b]4;1;rgb:ff/00/00\x07" +
                                             "\x1b[K\x1b[2J\x1b[0mplain text \x1b[6n");
        var result = new byte[size];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = pattern[i % pattern.Length];
        }
        return result;
    }

    /// <summary>
    /// Loads crash replay payloads from bundled benchmark resources.
    /// </summary>
    /// <returns>Replay payload byte arrays.</returns>
    private static byte[][] LoadCrashReplays()
    {
        // BenchmarkDotNet generates and runs from under the repo tree; walk up
        // to find the committed fuzz artifacts regardless of the artifacts path.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "tools", "fuzz-findings", "terminal")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            return []; // dev artifacts are not shipped; suites still run on generated payloads
        }

        var files = Directory.GetFiles(Path.Combine(dir.FullName, "tools", "fuzz-findings", "terminal"), "crash-*");
        Array.Sort(files, StringComparer.Ordinal);
        var payloads = new List<byte[]>(files.Length);
        foreach (var file in files)
        {
            // *.fixed.txt files are annotations, not raw byte streams.
            if (file.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            payloads.Add(File.ReadAllBytes(file));
        }
        return payloads.ToArray();
    }
}
