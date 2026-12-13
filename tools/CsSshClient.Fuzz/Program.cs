using CsSshClient.Fuzz.Targets;
using SharpFuzz;

namespace CsSshClient.Fuzz;

/// <summary>
/// Multi-target libFuzzer entry point (docs/prompt/0.1.5/plan.md). Selected via
/// <c>--target=&lt;name&gt;</c> (passed by libfuzzer-dotnet as <c>--target_arg</c>).
/// Outside libFuzzer, SharpFuzz falls back to single-file replay mode and reads
/// the input path from args[1] - so the replay invocation puts the file FIRST:
/// <c>CsSshClient.Fuzz.exe &lt;inputfile&gt; --target=cli</c> (the
/// crash-reproduction path used by tools/fuzz-repro.ps1).
/// Contract per target: only the documented expected exception may be caught;
/// anything else must crash libFuzzer so it is recorded as a finding.
/// </summary>
internal static class Program
{
    /// <summary>Dispatches to the selected target's fuzz loop.</summary>
    /// <param name="args">--target=&lt;name&gt; plus (replay mode) an input file path.</param>
    /// <returns>0 on normal completion; 2 on usage error.</returns>
    private static int Main(string[] args)
    {
        // Parse --target=<name>; remaining args are SharpFuzz's replay input path.
        var target = args.FirstOrDefault(a => a.StartsWith("--target=", StringComparison.Ordinal))?["--target=".Length..];
        switch (target)
        {
            case "cli":
                Fuzzer.LibFuzzer.Run(CliTarget.Run);
                return 0;
            case "json":
                Fuzzer.LibFuzzer.Run(JsonTarget.Run);
                return 0;
            case "agent":
                Fuzzer.LibFuzzer.Run(AgentTarget.Run);
                return 0;
            case "sshconfig":
                Fuzzer.LibFuzzer.Run(SshConfigTarget.Run);
                return 0;
            case "forwardspec":
                Fuzzer.LibFuzzer.Run(ForwardSpecTarget.Run);
                return 0;
            case "proxyjump":
                Fuzzer.LibFuzzer.Run(ProxyJumpTarget.Run);
                return 0;
            default:
                // Fail fast on typos - fuzzing the wrong surface silently would
                // waste the whole campaign budget.
                Console.Error.WriteLine("usage: CsSshClient.Fuzz [inputfile] --target=cli|json|agent|sshconfig|forwardspec|proxyjump");
                return 2;
        }
    }
}
