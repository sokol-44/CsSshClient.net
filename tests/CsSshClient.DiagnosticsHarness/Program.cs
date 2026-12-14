using CsSshClient.Core.Services;

var mode = args.Length > 0 ? args[0] : "";
var dumpDir = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "csssh-harness");
Directory.CreateDirectory(dumpDir);
var diag = DiagnosticsConfigLoader.Load(new DiagnosticsConfigOverrides(DumpDirectory: dumpDir, CrashDumpMode: "managed"));
using var dumper = new DumpAndExitService(() => "harness", () => Environment.Exit(DumpAndExitService.LastExitCode), dumpDir);

switch (mode)
{
    case "watchdog":
        dumper.Trigger("watchdog", DumpAndExitService.WatchdogExitCode);
        await Task.Delay(3000);
        return 99;
    case "crash":
        DumpAndExitService.LastExitCode = DumpAndExitService.CrashDumpExitCode;
        var path = DumpAndExitService.TriggerAndWriteNow("crash", "harness.crash", new CrashReport("System.Exception", "boom", "System.Exception: boom", true, Environment.CurrentManagedThreadId, "", "n/a", false, null), dumpDir, TextWriter.Null);
        Console.WriteLine(path);
        return DumpAndExitService.LastExitCode;
    default:
        Console.WriteLine("unknown");
        return 2;
}
