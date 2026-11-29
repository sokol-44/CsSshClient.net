using BenchmarkDotNet.Running;

namespace LightSshClient.Benchmarks;

/// <summary>
/// Dev-only entry point. <see cref="BenchmarkSwitcher"/> exposes the documented
/// CLI (<c>--filter</c>, <c>--list flat</c>, <c>--artifacts</c>) without code edits.
/// </summary>
public static class Program
{
    /// <summary>Discovers all benchmark classes in this assembly and honours BDN CLI args.</summary>
    /// <param name="args">Arguments passed after <c>--</c> by <c>dotnet run -c Release</c>.</param>
    public static void Main(string[] args) =>
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
