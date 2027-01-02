using System.Globalization;
using CsSshClient.Core.Services;
using CsSshClient.Ssh;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// Startup diagnostics bootstrap (docs/project-prompts/0.1.2-debug.md §1): reads the
/// <c>LIGHTSSH_DEBUG</c> environment variable (1|2|3) and enables SSH
/// diagnostics before the first connect. CLI flags (-v/-vv/-vvv) arrive in
/// 0.1.3 and will call the same <see cref="SshDiagnostics.Enable"/> seam.
/// Invalid or absent values leave diagnostics Off (zero behavior change).
/// </summary>
public static class DiagnosticsBootstrap
{
    /// <summary>Environment variable name (documented in docs/usage.md).</summary>
    public const string EnvironmentVariable = "LIGHTSSH_DEBUG";

    /// <summary>
    /// Applies the environment setting; safe to call once at process start.
    /// </summary>
    /// <param name="value">
    /// Raw variable value; typically <c>Environment.GetEnvironmentVariable(EnvironmentVariable)</c>.
    /// Only exactly "1", "2", "3" enable a level — anything else is ignored.
    /// </param>
    public static void ApplyFromEnvironment(string? value)
    {
        // Strict match: "0", "true", " 2", garbage → Off (recommended action:
        // fail silent, diagnostics must never change startup behavior by accident).
        if (value is "1" or "2" or "3")
        {
            SshDiagnostics.Enable((DiagnosticLevel)int.Parse(value, CultureInfo.InvariantCulture));
        }
    }
}
