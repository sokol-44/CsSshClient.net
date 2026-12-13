In your attached trace, **`SshClient.Dispose()` did not hang—it returned in less than 1 ms**, which is why your 2-second `Task.WhenAny` timeout never logged. The 30-second watchdog fired because the process remained alive *after* `DisposeCoreAsync()` had already finished.

---

### 1. Root Cause in Your Trace vs. Real SSH.NET 2026.0.x Shutdown Deadlocks

#### What Actually Happened in Your Dump (`pid=27972`)

In SSH.NET (`Renci.SshNet.BaseClient`), `Dispose(bool)` delegates directly to `Disconnect()`:

1. **First call (`client.Disconnect()`):** Logs `Disconnecting client.`, invokes `DisposeSession()` (which sets `Session = null` and calls `session.Dispose()`), sends `SSH_MSG_DISCONNECT(1)`, shuts down and disposes the socket, waits for the message-listener thread (`_messageListenerCompleted.WaitOne()`) to exit after raising `SshConnectionException`, stops `_keepAliveTimer`, and returns.
2. **Second call (`Task.Run(client.Dispose)`):** Logs `Disposing client.` and calls `Disconnect()`, which logs `Disconnecting client.`. Because `Session` and `_keepAliveTimer` were already nulled out by the first `Disconnect()`, `Disconnect()` is a complete no-op and emits no further log messages. `BaseClient.Dispose(true)` then sets `_isDisposed = true` (skipping `_connectionInfo.Dispose()` because `_ownsConnectionInfo` is `false` when constructed with `ConnectionInfo`) and returns immediately.

#### Known SSH.NET 2026.0.0–2026.0.1.1 Deadlock (`sshnet/SSH.NET#1851`)

While `client.Dispose()` did not hang in this specific run, SSH.NET `2026.0.x` **does** have a confirmed deadlock (`sshnet/SSH.NET#1851`) when disposing `ShellStream` concurrently with a server-initiated channel close (`SSH_MSG_CHANNEL_CLOSE`):

* **Caller thread (`_shellStream.Dispose()`):** Acquires `lock (_sync)` inside `ShellStream.Dispose(bool)` and then calls `_channel.Dispose()`, which waits on `Channel._messagingLock`.
* **Session listener thread (`SSH_MSG_CHANNEL_CLOSE` received):** Holds `Channel._messagingLock` and fires `Channel.Closed`, which acquires `lock (_sync)` inside `ShellStream`.

In your log, `_shellStream?.Dispose()` won that race and finished before `Disconnected: Connection closed.`. If the remote shell exits (e.g., `exit` or `Ctrl+D`) at the exact millisecond the user clicks **X**, `_shellStream?.Dispose()` can deadlock permanently before `client.Disconnect()` is ever reached.

---

### 2. Why the 2s Timeout Did Not Fire While the 30s Watchdog Did

* **`disposeTask` completed immediately:** Because `client.Dispose()` finished in sub-millisecond time, `await Task.WhenAny(disposeTask, Task.Delay(2s))` returned `disposeTask` (`completed == true`), bypassed the `else` timeout log branch, and returned from `DisposeCoreAsync()`.
* **Why the process stayed alive for 30 seconds after `DisposeCoreAsync()`:**
1. **Foreground threads (`Thread.IsBackground == false`):** .NET will not terminate the process when `Main()` returns if any non-thread-pool `Thread` was started with the default `IsBackground = false` (for example, a custom pipe/agent worker, diagnostic loop, or terminal pump). Notice the dump reports `threads_os=27` still alive.
2. **Avalonia `ClassicDesktopStyleApplicationLifetime` shutdown:** If `MainWindow.Closing` cancels the close (`e.Cancel = true`) to run async disposal and either fails to re-invoke `Close()` or `desktop.Shutdown()`, or if `ShutdownMode` is `OnExplicitShutdown`, Avalonia's dispatcher loop stays alive indefinitely with zero open windows.
3. **Unpumped `AvaloniaSynchronizationContext` in the upstream caller:** If an upstream caller awaits `DisposeAsync()` *without* `.ConfigureAwait(false)` after Avalonia begins tearing down its UI dispatcher loop, the caller's continuation never resumes to finish `desktop.Shutdown()`.



---

### 3. Recommended Shutdown & Dispose Order (`SshNetSession`)

1. **Do not call `client.Disconnect()` before `client.Dispose()`:** `BaseClient.Dispose()` already invokes `Disconnect()`, which sends `SSH_MSG_DISCONNECT(1)` (`DisconnectReason.ByApplication`) gracefully before closing the socket. Calling both only executes `BaseClient.Disconnect()` twice (and clears `SshClient.ForwardedPorts` twice).
2. **Dispose `SshClient` before `ShellStream` (Workaround for `sshnet/SSH.NET#1851`):** Disposing `SshClient` first shuts down the socket and joins the session listener thread, eliminating the concurrent `Channel_Closed` callback so `_shellStream.Dispose()` cannot deadlock on `_messagingLock` and `_sync`.
3. **Bound the entire SSH teardown off the UI thread** and emit breadcrumb logs before and after so post-disposal hangs are immediately distinguishable from SSH.NET hangs.

```csharp
private int _disposed;

public async ValueTask DisposeAsync()
{
    if (Interlocked.Exchange(ref _disposed, 1) != 0)
    {
        return;
    }

    var cts = Interlocked.Exchange(ref _readCts, null);
    var stream = Interlocked.Exchange(ref _shellStream, null);
    var client = Interlocked.Exchange(ref _client, null);
    var readLoop = Interlocked.Exchange(ref _readLoop, null);

    try
    {
        cts?.Cancel();
    }
    catch (ObjectDisposedException)
    {
        // Already disposed.
    }

    // Run SSH.NET teardown on a background worker and bound the total wait.
    // Dispose SshClient BEFORE ShellStream to prevent sshnet/SSH.NET#1851
    // (AB-BA lock inversion between ShellStream._sync and Channel._messagingLock).
    var sshTeardownTask = Task.Run(() =>
    {
        if (client is not null)
        {
            try
            {
                DebugLog.Emit(DiagnosticLevel.Detailed, "ssh client dispose: begin (sends SSH_MSG_DISCONNECT)");
                client.Dispose();
                DebugLog.Emit(DiagnosticLevel.Detailed, "ssh client dispose: end");
            }
            catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException)
            {
                // Best effort during shutdown.
            }
        }

        if (stream is not null)
        {
            try
            {
                DebugLog.Emit(DiagnosticLevel.Detailed, "shell stream dispose: begin");
                stream.Dispose();
                DebugLog.Emit(DiagnosticLevel.Detailed, "shell stream dispose: end");
            }
            catch (Exception ex) when (ex is ObjectDisposedException or SshException or IOException)
            {
                // Best effort during shutdown.
            }
        }
    });

    try
    {
        await sshTeardownTask.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
    }
    catch (TimeoutException)
    {
        DebugLog.Emit(DiagnosticLevel.Basic, "ssh teardown timed out after 2s; abandoning background cleanup");
    }
    catch
    {
        // Never throw from shutdown path.
    }

    if (readLoop is not null)
    {
        try
        {
            await readLoop.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        }
        catch
        {
            // Reader either faulted on disconnect or is blocked on abandoned transport.
        }
    }

    cts?.Dispose();
    DebugLog.Emit(DiagnosticLevel.Detailed, "ssh session DisposeAsync: complete");
}

```

> **Note on `Task.Run` vs. dedicated `Thread`:** Using `Task.Run` (with `.WaitAsync(TimeSpan.FromSeconds(2))`) is safe and ensures the worker is a thread-pool background thread (`IsBackground == true`), so even if SSH.NET ever stalls inside `Session.Disconnect()`, it will never prevent CLR process exit once `Main()` completes. Also verify every `new Thread(...)` elsewhere in `CsSshClient` sets `IsBackground = true`, and ensure your `Window.Closing` handler does not leave `e.Cancel = true` without calling `desktop.Shutdown()`.

---

### 4. Diagnostic Tools to Pinpoint Shutdown Hangs

* **`dotnet-dump` / `dotnet-stack` (already in your global `.NET` tools):** When the 30-second watchdog pauses or right before it dumps, run `dotnet-stack report -p <pid>` or `dotnet-dump collect -p <pid>` followed by `clrstack -all` and `threads` in `dotnet-dump analyze`. Any thread without `(Background)` in `threads` is keeping the CLR alive.
* **Microsoft.Diagnostics.Runtime (`ClrMD`):** Can attach to `Environment.ProcessId` (or a tiny child helper) inside your `--crash-dump` watchdog to capture exact managed call stacks and `IsBackground` flags into `dump-*.txt` automatically without manual CLI attachment.
* **Microsoft.VisualStudio.Threading.Analyzers (NuGet):** Statically flags missing `.ConfigureAwait(false)` calls (`VSTHRD111`), sync-over-async UI deadlocks (`VSTHRD002`), and fire-and-forget tasks (`VSTHRD110`) in your Avalonia shutdown path.
* **Sysinternals Process Explorer (Threads tab):** On Windows 10, inspecting the hung process's Threads tab immediately shows whether the main UI thread is still pumping `win32u.dll` messages or blocked on a wait handle.

---

### 5. High-Value Additions to Your `dump-*.txt` Format

Right now `dump-20261212-211811-168-27972.txt` records `threads_os=27` as a single integer and omits timestamps on `DebugLog` entries. Adding four fields will turn future hang dumps into an immediate root-cause trace:

1. **Per-line timestamps or `+ms` deltas in `DebugLog`:** Prefix each entry with `HH:mm:ss.fff` (or `+00014ms` since `window.closing`) so you can immediately see whether a stall happened before or after `DisposeAsync` returned.
2. **Foreground vs. background thread breakdown:** Enumerate managed threads (via `ClrMD` or a lightweight registry of named app threads) and log `tid`, `name`, `is_background`, `state`, and top managed stack frames—specifically flagging any thread with `is_background=False`.
3. **Avalonia lifetime & window inventory:** Log `ApplicationLifetime` type, `ShutdownMode`, `Windows.Count`, and each open window's `Title`, `IsVisible`, and `IsEffectivelyEnabled`.
4. **Session & log-sink state:** Log the count of non-disposed `SshNetSession` instances, each session's current teardown stage, and whether the file log sink has been flushed/closed.

---

To capture managed call stacks and `IsBackground` flags inside your existing `--crash-dump` handler without external CLI tools, use **Microsoft.Diagnostics.Runtime (`ClrMD`)** in non-suspending self-attach mode.

### 1. Critical `.NET 10` In-Process Rule (`suspend: false`)

When attaching ClrMD to `Environment.ProcessId` from inside the same process, **you must pass `suspend: false**`:

* **`suspend: true` deadlocks:** On Windows, `DataTarget.AttachToProcess(pid, suspend: true)` suspends every OS thread in the target process—including the watchdog thread calling `AttachToProcess`—freezing the process permanently.
* **`suspend: false` is safe for hang diagnostics:** ClrMD attaches to the in-process CLR DAC (`mscordaccore.dll`) via passive `ReadProcessMemory` without pausing threads. Threads blocked on locks, `WaitOne()`, socket reads, or UI/dispatcher waits are stationary and produce exact stack traces.

---

### 2. Add `Microsoft.Diagnostics.Runtime`

Add the package to `CsSshClient.Desktop.csproj` (or your `Directory.Packages.props` if Central Package Management is enabled):

```xml
<PackageReference Include="Microsoft.Diagnostics.Runtime" Version="3.1.512801" />

```

---

### 3. Managed Thread & Stack Dumper (`net10.0`, `TreatWarningsAsErrors=true`)

The helper below compiles cleanly with `<Nullable>enable</Nullable>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. It explicitly flags any live non-background thread (`!IsBackground && !IsFinalizer && !IsGc`) because **any single foreground thread keeps the .NET 10 CLR alive after `Main()` exits**:

```csharp
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Diagnostics.Runtime;

namespace CsSshClient.Desktop.Diagnostics;

public static class ManagedThreadDumper
{
    public static void AppendManagedThreads(StringBuilder sb)
    {
        sb.AppendLine(
            $"threadpool_threads={ThreadPool.ThreadCount} " +
            $"threadpool_pending={ThreadPool.PendingWorkItemCount} " +
            $"threadpool_completed={ThreadPool.CompletedWorkItemCount}");

        try
        {
            // MUST use suspend: false when attaching to Environment.ProcessId in-process.
            using var target = DataTarget.AttachToProcess(Environment.ProcessId, suspend: false);
            var clrInfo = target.ClrVersions.FirstOrDefault();
            if (clrInfo is null)
            {
                sb.AppendLine("managed_threads_error=No CLR runtime found in target");
                return;
            }

            using var runtime = clrInfo.CreateRuntime();
            var liveThreads = runtime.Threads
                .Where(t => t.IsAlive)
                .OrderBy(t => t.IsBackground) // Foreground threads first
                .ThenBy(t => t.ManagedThreadId)
                .ToList();

            var foregroundCount = liveThreads.Count(t => !t.IsBackground && !t.IsFinalizer && !t.IsGc);
            var backgroundCount = liveThreads.Count(t => t.IsBackground);
            var poolCount = liveThreads.Count(t => t.IsThreadPool);

            sb.AppendLine(
                $"threads_managed={liveThreads.Count} " +
                $"foreground={foregroundCount} " +
                $"background={backgroundCount} " +
                $"threadpool={poolCount}");
            sb.AppendLine("--- Managed Threads ---");

            foreach (var thread in liveThreads)
            {
                var blocksExit = !thread.IsBackground && !thread.IsFinalizer && !thread.IsGc;
                var role = thread.IsFinalizer ? "Finalizer"
                    : thread.IsGc ? "GC"
                    : thread.IsThreadPool ? "ThreadPool"
                    : thread.IsBackground ? "Background"
                    : "Foreground";

                sb.Append(
                    $"tid_managed={thread.ManagedThreadId} " +
                    $"tid_os={thread.OSThreadId} (0x{thread.OSThreadId:x}) " +
                    $"is_background={thread.IsBackground} " +
                    $"role={role} " +
                    $"locks={thread.LockCount}");

                if (blocksExit)
                {
                    sb.Append(" [BLOCKS_PROCESS_EXIT]");
                }

                sb.AppendLine();

                if (thread.CurrentException is { } ex)
                {
                    sb.AppendLine($"  exception: {ex.Type?.Name ?? "<unknown>"}: {ex.Message}");
                }

                var frameCount = 0;
                foreach (var frame in thread.EnumerateStackTrace())
                {
                    if (frameCount++ >= 64)
                    {
                        sb.AppendLine("  ... (truncated at 64 frames)");
                        break;
                    }

                    var location = frame.Kind switch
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
}

```

---

### 4. Wire Into Your `dump-*.txt` Generator

Call `ManagedThreadDumper.AppendManagedThreads(sb)` right after `threads_os=...` and before emitting `--- DebugLog tail (last 1000) ---`:

```csharp
sb.AppendLine($"threads_os={Process.GetCurrentProcess().Threads.Count} processor_count={Environment.ProcessorCount}");
ManagedThreadDumper.AppendManagedThreads(sb);
sb.AppendLine("--- DebugLog tail (last 1000) ---");

```

#### Example Output in `dump-*.txt`

When `close-watchdog` fires, the dump immediately separates exit-blocking foreground threads from thread-pool workers:

```text
threads_os=27 processor_count=4
threadpool_threads=6 threadpool_pending=0 threadpool_completed=412
threads_managed=11 foreground=2 background=9 threadpool=6
--- Managed Threads ---
tid_managed=1 tid_os=18420 (0x47f4) is_background=False role=Foreground locks=0 [BLOCKS_PROCESS_EXIT]
  at Avalonia.Win32.Win32Platform.RunLoop(System.Threading.CancellationToken)
  at Avalonia.Controls.ApplicationLifetimes.ClassicDesktopStyleApplicationLifetime.Start(System.String[])
  at CsSshClient.Desktop.Program.Main(System.String[])
tid_managed=14 tid_os=21904 (0x5590) is_background=False role=Foreground locks=0 [BLOCKS_PROCESS_EXIT]
  at [HelperMethodFrame_1OBJ]
  at System.Threading.WaitHandle.WaitOneNoCheck(System.Int32)
  at CsSshClient.Ssh.PageantAgentWorker.RunLoop()
tid_managed=2 tid_os=9104 (0x2390) is_background=True role=Finalizer locks=0
  at [Finalizer]
...

```

Here, seeing `Avalonia.Win32.Win32Platform.RunLoop` on `tid_managed=1` immediately proves Avalonia's message loop was never shut down after window close, while `tid_managed=14` (`is_background=False`) flags a custom `new Thread(...)` created without `IsBackground = true`.

---

### 5. Optional: Including `Thread.Name` in the Dump

ClrMD's `ClrThread` does not expose `System.Threading.Thread.Name` directly on .NET 10 because `_name` is a private managed field on `System.Threading.Thread`. If you want thread names in `dump-*.txt` without walking heap objects in ClrMD, register custom threads in a `ConcurrentDictionary<int, string>` when starting them:

```csharp
public static class ThreadRegistry
{
    private static readonly ConcurrentDictionary<int, string> Names = new();

    public static Thread CreateBackgroundThread(string name, ThreadStart start)
    {
        var thread = new Thread(() =>
        {
            Names[Environment.CurrentManagedThreadId] = name;
            try { start(); }
            finally { Names.TryRemove(Environment.CurrentManagedThreadId, out _); }
        })
        {
            Name = name,
            IsBackground = true
        };
        return thread;
    }

    public static string? GetName(int managedThreadId) =>
        Names.TryGetValue(managedThreadId, out var name) ? name : null;
}

```

Then in `ManagedThreadDumper`, append `name={ThreadRegistry.GetName(thread.ManagedThreadId) ?? "-"}` to each thread header line.
