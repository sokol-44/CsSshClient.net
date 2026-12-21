using System.Text;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia.Bridge;

// .NET port of xterm.js test/fixtures/escape_sequence_files/run_tests3.py.
// Runs every .in/.text pair and prints pass/error + coverage, mirroring the
// Python runner's output layout (two columns, 40-char cells).

var baseDir = Path.Combine(AppContext.BaseDirectory, "XtermEscapeSequences");
if (!Directory.Exists(baseDir))
{
    Console.Error.WriteLine($"Fixture dir not found: {baseDir}");
    return 1;
}

var notImpl = new HashSet<string>(StringComparer.Ordinal);
var notImplPath = Path.Combine(baseDir, "not_implemented.txt");
if (File.Exists(notImplPath))
{
    foreach (var l in File.ReadAllLines(notImplPath))
    {
        var t = l.Trim();
        if (t.Length > 0) notImpl.Add(t);
    }
}

var inFiles = Directory.GetFiles(baseDir, "*.in").OrderBy(p => p, StringComparer.Ordinal).ToArray();
int count = 0, passed = 0;
var output = new List<string>();

foreach (var inFile in inFiles)
{
    var name = Path.GetFileNameWithoutExtension(inFile);
    var textPath = Path.Combine(baseDir, name + ".text");
    if (!File.Exists(textPath)) continue;

    count++;
    var expectedLines = File.ReadAllLines(textPath);
    var inBytes = File.ReadAllBytes(inFile);

    string status;
    try
    {
        if (notImpl.Contains(name))
        {
            passed++;
            status = "\x1b[33mnot implemented\x1b[0m";
            output.Add(name);
            output.Add(status);
            continue;
        }

        using var bridge = new TerminalBridge(new TerminalOptions
        {
            Cols = 80, Rows = 25, ConvertEol = true,
            Scrollback = 1000, TermName = "xterm",
        });
        lock (bridge.AcquireLock()) bridge.Terminal.Feed(inBytes, inBytes.Length);

        var actual = new string[bridge.Terminal.Rows];
        lock (bridge.AcquireLock())
        {
            var disp = bridge.Terminal.Buffer.ViewportY;
            var total = bridge.Terminal.Buffer.ScrollbackCount + bridge.Terminal.Buffer.Rows;
            for (var y = 0; y < bridge.Terminal.Rows; y++)
            {
                var idx = disp + y;
                actual[y] = idx < total
                    ? bridge.Terminal.Buffer.TranslateLineToString(idx, trimRight: true)
                    : string.Empty;
            }
        }

        bool ok = true;
        if (expectedLines.Length != bridge.Terminal.Rows) ok = false;
        else
        {
            for (var y = 0; y < bridge.Terminal.Rows; y++)
            {
                var exp = y < expectedLines.Length ? expectedLines[y] : string.Empty;
                if (exp != actual[y]) { ok = false; break; }
            }
        }

        if (ok) { passed++; status = "\x1b[32mpass\x1b[0m"; }
        else
        {
            status = "\x1b[31merror\x1b[0m";
            // write actual to output/<name> like the Python runner
            var outDir = Path.Combine(baseDir, "output");
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            foreach (var l in actual) sb.AppendLine(l);
            File.WriteAllText(Path.Combine(outDir, name + ".actual"), sb.ToString());
        }
    }
    catch (Exception ex)
    {
        status = "\x1b[31mcrash: " + ex.GetType().Name + "\x1b[0m";
    }

    output.Add(name);
    output.Add(status);
}

// mirror Python's two-column print layout
for (var i = 0; i < (output.Count / 2) + 1; i++)
{
    var a = i * 2 < output.Count ? output[i * 2] : string.Empty;
    var b = i * 2 + 1 < output.Count ? output[i * 2 + 1] : string.Empty;
    var cell1 = a.Length > 0 ? a.PadRight(40) : new string(' ', 40);
    Console.Write(cell1);
    if (b.Length > 0) Console.Write(b);
    Console.WriteLine();
}

Console.WriteLine($"\x1b[33mcoverage: {passed}/{count} ({(count > 0 ? passed * 100 / count : 0)}%) tests passed.\x1b[0m");
return 0;