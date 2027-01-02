#if DEBUG
using System.Globalization;
using System.Text;
using Microsoft.Diagnostics.Runtime;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// Writes managed thread stack information into diagnostic dumps.
/// </summary>
internal static class ManagedThreadDumper
{
    /// <summary>
    /// Appends managed thread stacks and metadata to the dump builder.
    /// </summary>
    /// <param name="sb">Target string builder.</param>
    public static void AppendManagedThreads(StringBuilder sb)
    {
        sb.AppendLine("--- Managed threads ---");
        sb.AppendLine(CultureInfo.InvariantCulture, $"threadpool_threads={ThreadPool.ThreadCount} threadpool_pending={ThreadPool.PendingWorkItemCount} threadpool_completed={ThreadPool.CompletedWorkItemCount}");

        try
        {
            // MUST use suspend: false when attaching to Environment.ProcessId in-process.
            using DataTarget target = DataTarget.AttachToProcess(Environment.ProcessId, suspend: false);
            ClrInfo? clrInfo = target.ClrVersions.FirstOrDefault();
            if (clrInfo is null)
            {
                sb.AppendLine("managed_threads_error=No CLR runtime found in target");
                return;
            }

            using ClrRuntime runtime = clrInfo.CreateRuntime();
            List<ClrThread> liveThreads = runtime.Threads
                .Where(t => t.IsAlive)
                .OrderBy(t => t.ManagedThreadId)
                .ToList();

            int finalizerCount = liveThreads.Count(t => t.IsFinalizer);
            int gcCount = liveThreads.Count(t => t.IsGc);
            int otherCount = liveThreads.Count - finalizerCount - gcCount;

            sb.AppendLine(CultureInfo.InvariantCulture, $"threads_managed={liveThreads.Count} finalizer={finalizerCount} gc={gcCount} other={otherCount}");

            foreach (ClrThread thread in liveThreads)
            {
                string role = GetRole(thread);

                sb.AppendLine(CultureInfo.InvariantCulture, $"tid_managed={thread.ManagedThreadId} tid_os={thread.OSThreadId} (0x{thread.OSThreadId:x}) role={role} locks={thread.LockCount}");

                if (thread.CurrentException is { } ex)
                {
                    sb.AppendLine($"  exception: {ex.Type?.Name ?? "<unknown>"}: {ex.Message}");
                }

                int frameCount = 0;
                foreach (ClrStackFrame frame in thread.EnumerateStackTrace())
                {
                    if (frameCount++ >= 64)
                    {
                        sb.AppendLine("  ... (truncated at 64 frames)");
                        break;
                    }

                    string location = frame.Kind switch
                    {
                        ClrStackFrameKind.ManagedMethod => frame.Method?.Signature ?? frame.Method?.ToString() ?? "<unknown method>",
                        ClrStackFrameKind.Runtime => $"[{frame.FrameName ?? "Runtime"}]",
                        _ => frame.FrameName ?? $"0x{frame.InstructionPointer:x}"
                    };

                    sb.AppendLine($"  at {location}");
                }

                if (frameCount == 0)
                {
                    sb.AppendLine("  <native/unmanaged wait - no managed frames>");
                }
            }
        }
        catch (Exception ex)
        {
            // Never let ClrMD DAC issues prevent writing the DebugLog tail.
            sb.AppendLine($"managed_threads_error={ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// Determines a human-readable role label for a managed thread.
    /// </summary>
    /// <param name="thread">CLR thread to classify.</param>
    /// <returns>Thread role label.</returns>
    private static string GetRole(ClrThread thread)
    {
        if (thread.IsFinalizer)
        {
            return "Finalizer";
        }

        if (thread.IsGc)
        {
            return "GC";
        }
        return "Other";
    }
}
#endif
