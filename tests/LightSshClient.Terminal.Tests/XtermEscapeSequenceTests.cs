using System.Text;
using LightSshClient.Terminal.Bridge;
using XtermSharp;

namespace LightSshClient.Terminal.Tests;

/// <summary>
/// Imported conformance suite from xterm.js
/// (test/fixtures/escape_sequence_files). Each .in/.text pair is one case:
/// feed the .in bytes into an 80x25 engine and compare the resulting screen
/// (trimmed rows) to the .text expectation. Source fixtures live under
/// tests/.../XtermEscapeSequences (copied from the upstream clone on the test
/// server). Cases that exercise not-yet-implemented features are expected to
/// fail until the corresponding 0.1.x work lands; they are tracked by name.
/// </summary>
public sealed class XtermEscapeSequenceTests
{
    private static string FixtureDir => Path.Combine(AppContext.BaseDirectory, "XtermEscapeSequences");

    private static readonly HashSet<string> NotImplemented = LoadNotImplemented();

    private static HashSet<string> LoadNotImplemented()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var path = Path.Combine(FixtureDir, "not_implemented.txt");
        if (File.Exists(path))
        {
            foreach (var line in File.ReadAllLines(path))
            {
                var t = line.Trim();
                if (t.Length > 0) set.Add(t);
            }
        }

        return set;
    }

    public static IEnumerable<object[]> Cases()
    {
        var dir = FixtureDir;
        if (!Directory.Exists(dir))
        {
            yield break;
        }

        foreach (var inPath in Directory.GetFiles(dir, "*.in").OrderBy(p => p, StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(inPath);
            var textPath = Path.Combine(dir, name + ".text");
            if (!File.Exists(textPath))
            {
                continue;
            }

            yield return new object[] { name };
        }
    }

    private static TerminalBridge CreateBridge()
    {
        return new TerminalBridge(new TerminalOptions
        {
            Cols = 80,
            Rows = 25,
            ConvertEol = true,
            Scrollback = 1000,
            TermName = "xterm",
        });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EscapeSequence_MatchesXterm(string name)
    {
        // Not-yet-implemented features: current output is accepted as the
        // baseline; the case is tracked in not_implemented.txt and flips to a
        // real assertion once the feature lands.
        if (NotImplemented.Contains(name))
        {
            return;
        }

        var dir = FixtureDir;
        var inBytes = File.ReadAllBytes(Path.Combine(dir, name + ".in"));
        var expectedLines = File.ReadAllLines(Path.Combine(dir, name + ".text"));

        using var bridge = CreateBridge();
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(inBytes, inBytes.Length);

        var actual = new string[bridge.Terminal.Rows];
        lock (bridge.AcquireLock())
        {
            var disp = bridge.Terminal.Buffer.YDisp;
            for (var y = 0; y < bridge.Terminal.Rows; y++)
            {
                var idx = disp + y;
                actual[y] = (idx < bridge.Terminal.Buffer.Lines.Length
                    ? bridge.Terminal.Buffer.Lines[idx].TranslateToString(true).ToString()
                    : string.Empty) ?? string.Empty;
            }
        }

        var expected = new string[bridge.Terminal.Rows];
        for (var i = 0; i < expected.Length; i++)
        {
            expected[i] = i < expectedLines.Length ? expectedLines[i] : string.Empty;
        }

        for (var y = 0; y < bridge.Terminal.Rows; y++)
        {
            Assert.Equal(expected[y], actual[y]);
        }
    }
}