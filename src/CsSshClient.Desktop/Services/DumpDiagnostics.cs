using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CsSshClient.Core.Services;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// Collects desktop/terminal diagnostic state for dump output.
/// </summary>
internal static class DumpDiagnostics
{
    /// <summary>
    /// Registers the dump diagnostics callback.
    /// </summary>
    public static void Register()
    {
        DumpAndExitService.ExtraDumpSection = Append;
    }

    /// <summary>
    /// Appends desktop diagnostic sections to the dump builder.
    /// </summary>
    /// <param name="sb">Target string builder.</param>
    private static void Append(StringBuilder sb)
    {
        AppendAvaloniaState(sb);
        AppendLogSinkState(sb);
        AppendSessionState(sb);
#if DEBUG
        ManagedThreadDumper.AppendManagedThreads(sb);
#endif
    }

    /// <summary>
    /// Appends Avalonia UI/runtime state to the dump builder.
    /// </summary>
    /// <param name="sb">Target string builder.</param>
    private static void AppendAvaloniaState(StringBuilder sb)
    {
        try
        {
            var app = Application.Current;
            var lifetime = app?.ApplicationLifetime;
            sb.AppendLine("--- Avalonia lifetime ---");
            sb.AppendLine($"application={app?.GetType().FullName ?? "<null>"}");
            sb.AppendLine($"lifetime_type={lifetime?.GetType().FullName ?? "<null>"}");
            if (lifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                sb.AppendLine($"shutdown_mode={desktop.ShutdownMode}");
                sb.AppendLine($"main_window={(desktop.MainWindow?.Title is { } t ? Redact(t) : "<null>")}");
                var windows = desktop.Windows?.ToList() ?? new List<Avalonia.Controls.Window>();
                sb.AppendLine(CultureInfo.InvariantCulture, $"windows_count={windows.Count}");
                foreach (var w in windows)
                {
                    sb.AppendLine($"window title={Redact(w.Title ?? "")} is_visible={w.IsVisible} is_effectively_enabled={w.IsEffectivelyEnabled} is_focused={w.IsFocused}");
                }
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"avalonia_state_error={ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Appends log sink state to the dump builder.
    /// </summary>
    /// <param name="sb">Target string builder.</param>
    private static void AppendLogSinkState(StringBuilder sb)
    {
        try
        {
            sb.AppendLine("--- Log sink ---");
            var sink = LogFileSink.Current;
            sb.AppendLine(sink is null ? "log_sink=<none>" : $"log_sink {sink.DescribeState()}");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"log_sink_state_error={ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Appends active session metadata to the dump builder.
    /// </summary>
    /// <param name="sb">Target string builder.</param>
    private static void AppendSessionState(StringBuilder sb)
    {
        try
        {
            sb.AppendLine("--- Sessions ---");
            SessionDiagnosticsRegistry.Append(sb);
        }
        catch (Exception ex)
        {
            sb.AppendLine($"session_state_error={ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Redacts sensitive values for dump output.
    /// </summary>
    /// <param name="value">Value to redact.</param>
    /// <returns>Redacted value.</returns>
    private static string Redact(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Replace('\n', ' ').Replace('\r', ' ');
    }
}
