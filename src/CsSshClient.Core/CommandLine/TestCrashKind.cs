namespace CsSshClient.Core.CommandLine;

/// <summary>
/// 0.1.40 T1: crash source selected by the dev-only <c>--test-crash</c> switch.
/// Each kind exercises a different managed crash channel so the diagnostics
/// path (dump + log + handlers) can be verified end-to-end without waiting for
/// a real failure. Diagnostic-only; never persisted to a session profile.
/// </summary>
public enum TestCrashKind
{
    /// <summary>Throw from an Avalonia dispatcher callback (handler keeps the session alive).</summary>
    Ui,

    /// <summary>Throw from a dedicated non-pool foreground thread (AppDomain unhandled path).</summary>
    Background,

    /// <summary>Fault and drop a <see cref="System.Threading.Tasks.Task"/> (unobserved-exception path).</summary>
    Task,
}
