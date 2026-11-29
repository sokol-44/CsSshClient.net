using LightSshClient.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Renci.SshNet;

namespace LightSshClient.Ssh;

/// <summary>
/// Single entry point for SSH diagnostics (Facade pattern): sets the Core
/// <see cref="DebugLog"/> threshold AND bridges SSH.NET's internal ILogger
/// output via <see cref="SshNetLoggingConfiguration.InitializeLogging"/>.
/// This is the only sanctioned way to enable logging in production code —
/// calling DebugLog.Level alone leaves SSH.NET's banners/KEX logs detached.
/// Thread-safety: Enable/Disable are serialized; SSH.NET reads its factory
/// reference at logger-creation time, so mid-session swaps are benign.
/// </summary>
public static class SshDiagnostics
{
    private static readonly Lock Gate = new();

    /// <summary>
    /// Enables diagnostics at <paramref name="level"/> (idempotent; re-enabling
    /// at a different level swaps the threshold). Level Off behaves like
    /// <see cref="Disable"/>.
    /// </summary>
    /// <param name="level">Verbosity threshold (1–3); Off detaches everything.</param>
    public static void Enable(DiagnosticLevel level)
    {
        lock (Gate)
        {
            if (level == DiagnosticLevel.Off)
            {
                DisableCore();
                return;
            }

            DebugLog.Level = level;
            // SSH.NET creates loggers lazily from this factory; our adapter maps
            // Information→1, Debug→2, Trace→3, Warning/Error→1 (see SshNetLoggerAdapter).
            SshNetLoggingConfiguration.InitializeLogging(new SshNetLoggerFactory());
        }
    }

    /// <summary>Disables diagnostics: hub Off, SSH.NET back to NullLoggerFactory (idempotent).</summary>
    public static void Disable()
    {
        lock (Gate)
        {
            DisableCore();
        }
    }

    /// <summary>Shared detach path (caller holds <see cref="Gate"/>).</summary>
    private static void DisableCore()
    {
        DebugLog.Level = DiagnosticLevel.Off;
        SshNetLoggingConfiguration.InitializeLogging(NullLoggerFactory.Instance);
    }
}
