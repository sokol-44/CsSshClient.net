using System.Runtime.InteropServices;
using System.Text;
using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Services;

namespace CsSshClient.Desktop.Services;

/// <summary>
/// 0.1.40 T2: attaches a <c>WinExe</c> process to the console that launched it
/// so <c>-V</c>, <c>--help</c>, parse errors and diagnostic echoes are visible.
/// Windows GUI-subsystem processes start with no console; <c>AttachConsole</c>
/// gives them the parent's, after which the standard handles must be reopened
/// (the CLR may have cached null writers during startup). Best-effort by
/// design: diagnostics must never prevent the GUI from starting.
/// </summary>
public static class ConsoleAttachment
{
    /// <summary>Special process id: attach to the console of the parent process.</summary>
    private const uint AttachParentProcess = 0xFFFFFFFF;

    /// <summary>Win32 <c>ERROR_ACCESS_DENIED</c>: the process already owns a console.</summary>
    private const int ErrorAccessDenied = 5;

    /// <summary><c>MB_OK | MB_ICONINFORMATION | MB_SETFOREGROUND</c> for the no-console help fallback.</summary>
    private const uint MessageBoxFlags = 0x00000040 | 0x00010000;

    /// <summary>True when a usable console is available after <see cref="TryAttach"/>.</summary>
    public static bool Attached { get; private set; }

    /// <summary>
    /// Best-effort console attach. On Windows the process joins the parent
    /// console (if any) and reopens stdout/stderr; elsewhere the console is
    /// already inherited, so this is a no-op. Never throws.
    /// </summary>
    /// <returns>True when console output is usable.</returns>
    public static bool TryAttach()
    {
        // Unix terminals are inherited by child processes; nothing to attach.
        if (!OperatingSystem.IsWindows())
        {
            Attached = true;
            return true;
        }

        try
        {
            if (AttachConsole(AttachParentProcess) == 0)
            {
                var error = Marshal.GetLastWin32Error();
                // 5 = already attached (e.g. launched from a console host);
                // anything else (6 = no parent console, Explorer launch) means
                // there is no console to write to.
                if (error != ErrorAccessDenied)
                {
                    Attached = false;
                    return false;
                }
            }

            Attached = TryReopenStreams();
            return Attached;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or DllNotFoundException or EntryPointNotFoundException)
        {
            // Diagnostics are best-effort: a missing kernel32 export or a
            // detached console must not abort startup.
            Attached = false;
            return false;
        }
    }

    /// <summary>
    /// Usage text used by the no-console fallback. Exposed as a pure helper so
    /// tests can assert the content without opening a message box.
    /// </summary>
    /// <returns>The same text <see cref="CommandLineParser.Usage"/> prints.</returns>
    public static string UsageFallbackText() => CommandLineParser.Usage;

    /// <summary>
    /// Prints the usage text when a console is attached; otherwise writes a
    /// durable <c>usage.txt</c> under the dump directory and shows a message box
    /// (Windows). Used for <c>-h</c>/<c>--help</c> before Avalonia starts.
    /// </summary>
    public static void ShowUsage()
    {
        var usage = UsageFallbackText();
        if (Attached)
        {
            Console.Out.WriteLine(usage);
            return;
        }

        // No console: leave a copy on disk, then surface a dialog so an
        // Explorer launch is not a silent no-op.
        try
        {
            var directory = DumpAndExitService.DefaultDumpDirectory();
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "usage.txt"), usage, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort only: the message box below is the primary fallback.
        }

        if (OperatingSystem.IsWindows())
        {
            var shown = MessageBoxW(IntPtr.Zero, usage, "CsSshClient - usage", MessageBoxFlags);
            if (shown == 0)
            {
                // Best effort: usage.txt above already holds the full text.
                DebugLog.Emit(DiagnosticLevel.Detailed, "usage message box could not be shown");
            }
        }
    }

    /// <summary>Reopens stdout/stderr after the attach, with a CONOUT$ fallback.</summary>
    private static bool TryReopenStreams()
    {
        try
        {
            var stdout = Console.OpenStandardOutput();
            var stderr = Console.OpenStandardError();
            if (stdout.CanWrite && stderr.CanWrite)
            {
                // Synchronized: background dump/log threads write concurrently.
                Console.SetOut(SynchronizedWriter(stdout));
                Console.SetError(SynchronizedWriter(stderr));
                return true;
            }
        }
        catch (IOException)
        {
            // Fall through to the device-name fallback below.
        }
        catch (UnauthorizedAccessException)
        {
            // Fall through to the device-name fallback below.
        }

        return TryOpenConsoleDevice();
    }

    /// <summary>Last-resort handle: open the console output device directly.</summary>
    private static bool TryOpenConsoleDevice()
    {
        try
        {
            var stdout = new FileStream("CONOUT$", FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            var stderr = new FileStream("CONOUT$", FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            Console.SetOut(SynchronizedWriter(stdout));
            Console.SetError(SynchronizedWriter(stderr));
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>UTF-8, auto-flushing writer safe for concurrent writers.</summary>
    private static TextWriter SynchronizedWriter(Stream stream)
        => TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true });

    /// <summary>kernel32 console attach; returns 0 on failure (see GetLastWin32Error).</summary>
    // DllImport (not LibraryImport) on purpose: the source generator would require
    // AllowUnsafeBlocks project-wide for a single blittable call.
#pragma warning disable SYSLIB1054
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint AttachConsole(uint dwProcessId);

    /// <summary>user32 modal message box (Unicode).</summary>
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
#pragma warning restore SYSLIB1054
}
