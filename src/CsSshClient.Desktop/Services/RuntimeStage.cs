using CsSshClient.Core.Services;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.1.40 T4: last-known application stage, included in every crash dump as
/// <c>stage=</c>. Updated from UI entry points only (tab lifecycle, connect,
/// terminal attach) so the value names the last action without carrying
/// secrets — host/user/port are already non-secret profile metadata.
/// Thread-safe: connect callbacks run on SSH worker threads.
/// </summary>
public static class RuntimeStage
{
    private static readonly Lock Gate = new();
    private static string _current = "startup";

    /// <summary>Current stage label; never null.</summary>
    public static string Current
    {
        get
        {
            lock (Gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Sets the current stage; blank input is ignored.</summary>
    /// <param name="stage">Short non-secret label (for example <c>tabs.new</c>).</param>
    public static void Set(string stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) return;
        lock (Gate)
        {
            _current = stage;
        }
        // 0.1.40 T5: every stage transition is also a lifecycle log marker, so
        // the session log names the last action even when the dump is missing.
        DebugLog.Emit(DiagnosticLevel.Basic, $"stage={stage}");
    }

    /// <summary>Restores the startup value (test helper).</summary>
    public static void Reset()
    {
        lock (Gate)
        {
            _current = "startup";
        }
    }
}
