namespace LightSshClient.Core.Services;

/// <summary>
/// Progressive verbosity levels for debug/verbose diagnostics
/// (docs/project-prompts/0.1.2-debug.md §1, mirroring OpenSSH -v/-vv/-vvv).
/// Numeric values double as the <c>debugN:</c> prefix number.
/// </summary>
public enum DiagnosticLevel
{
    /// <summary>No diagnostics (default; zero behavior change).</summary>
    Off = 0,

    /// <summary>Level 1 (-v): connection lifecycle, banners, negotiated algorithms, host-key outcome, auth results, disconnect reasons.</summary>
    Basic = 1,

    /// <summary>Level 2 (-vv): full KEX lists, auth state transitions, channel/PTY/resize events, keepalive probes.</summary>
    Detailed = 2,

    /// <summary>Level 3 (-vvv): low-level protocol detail available from the transport library.</summary>
    Trace = 3,
}