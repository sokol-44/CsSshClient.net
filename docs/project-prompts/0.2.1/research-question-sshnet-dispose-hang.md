# Research question: SSH.NET 2026.0.1.1 hangs on Dispose/Disconnect during app close (Windows, .NET 10)

## Context

- App: CsSshClient.net (Avalonia desktop SSH client), .NET 10, Windows 10 x64. https://github.com/sokol-44/CsSshClient.net
- SSH library: SSH.NET `2026.0.1.1` (package id `SSH.NET`).
- Server: OpenSSH_10.0p2 Debian-7+deb13u4.
- Session is a normal interactive shell (`SshClient.CreateShellStream`, PTY `xterm-256color`).
- Diagnostics: `--crash-dump --foreground --log-file=...` enabled; DebugLog is an unfiltered in-memory ring + file sink.
- Close path: user clicks window X -> Avalonia window closes -> session is disposed (`DisposeAsync` -> `DisposeCoreAsync`).

## Symptom

After clicking X (normal close), the process stays alive forever and keeps the session log file locked. A 30s close watchdog (`Task.Delay` in `Task.Run`) fires and writes a dump, proving the process is alive but stuck.

This reproduces consistently on a clean rebuilt binary (startup log confirms fresh build):

```text
debug1: startup pid=27972 git=179cab93 activeDevel version=0.2.0.0 build_time=2026-12-12_21:17:11 verbosity=1
...
debug1: stage=window.closing
debug1: window close requested
debug1: stage=window.closed
debug3: Sending message SSH_MSG_CHANNEL_EOF(96) ...
debug3: Sending message SSH_MSG_CHANNEL_CLOSE(97) ...
debug3: Received message SSH_MSG_CHANNEL_REQUEST(98) ...
debug3: Received message SSH_MSG_CHANNEL_CLOSE(97) ...
debug1: Disconnected: Connection closed.
debug2: sending SSH_MSG_DISCONNECT (graceful shutdown)
debug1: Disconnecting client.                          <- SSH.NET (from our Disconnect() call)
debug2: [..] Disposing session.
debug1: [..] Disconnecting session.
debug3: [..] Sending message SSH_MSG_DISCONNECT(1) ...
debug2: [..] Shutting down socket.
debug2: [..] Disposing socket.
debug2: [..] Disposed socket.
debug1: [..] Raised exception (SshConnectionException: connection aborted by software on host machine)
debug2: Disposing client.                              <- SSH.NET (from our Dispose() call)
debug1: Disconnecting client.                          <- SSH.NET (Dispose() calls Disconnect() again) -- HANGS HERE
... no more lines for 30s ...
debug1: stage=close.watchdog.timeout
debug1: close watchdog: process still alive 30s after window close; forcing dump
```

Key observations:
- First `Disconnecting client.` comes from our explicit `client.Disconnect()` and it completes (socket is disposed after it).
- Then we call `client.Dispose()`. SSH.NET logs `Disposing client.` and then `Disconnecting client.` again (Dispose internally disconnects again) and never returns.
- The `SshConnectionException` ("connection aborted by software on host machine") appears between Disconnect() finishing its socket shutdown and our Dispose() call - likely from an SSH.NET internal receive/thread after socket shutdown.

## Current disposal code (SshNetSession.DisposeCoreAsync)

```csharp
_readCts?.Cancel();
_shellStream?.Dispose(); // unblock ShellStream.Read

if (_readLoop is not null)
{
    try { await _readLoop.ConfigureAwait(false); }
    catch { /* already surfaced */ }
}

if (_client is { } client)
{
    try
    {
        if (client.IsConnected)
        {
            DebugLog.Emit(DiagnosticLevel.Detailed, "sending SSH_MSG_DISCONNECT (graceful shutdown)");
            client.Disconnect();
        }
    }
    catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException)
    {
        // Transport already gone; nothing to disconnect gracefully.
    }

    try
    {
        // SSH.NET Dispose() may block after a completed Disconnect() (seen with
        // 2026.0.1.1 on Windows). Bound the wait so app shutdown cannot hang and
        // keep the session log file locked.
        var disposeTask = Task.Run(client.Dispose);
        var completed = await Task.WhenAny(disposeTask, Task.Delay(TimeSpan.FromSeconds(2))).ConfigureAwait(false) == disposeTask;
        if (completed)
        {
            await disposeTask.ConfigureAwait(false); // propagate unexpected faults
        }
        else
        {
            DebugLog.Emit(DiagnosticLevel.Basic, "ssh client dispose timed out after disconnect");
        }
    }
    catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException)
    {
        // Best effort.
    }
    _client = null;
}
```

## The mystery

The 2s timeout **did not fire** (no `ssh client dispose timed out after disconnect` line in the log). But the 30s watchdog **did** fire. Both use `Task.Delay` / async patterns.

This means either:
- `client.Dispose()` completed (or faulted) in a way that made `completed == true` and then `await disposeTask` hung? (but `disposeTask` would already be completed)
- `client.Dispose()` is blocking the thread pool in a way that prevents the `Task.Delay` continuation/timer from running? (but the 30s watchdog `Task.Delay` did fire)
- `client.Disconnect()` is the one actually hanging now (not Dispose())? (but log shows Disconnect() completed and Dispose() was entered - `Disposing client.` appears after Disconnect() sequence)
- the await continuation is deadlocked on a synchronization context? (`ConfigureAwait(false)` is used; watchdog also uses `ConfigureAwait(false)` and works)
- something else.

Also note: the whole close/dispose may be running under an Avalonia/UI shutdown context. `DisposeAsync()` is awaited with `ConfigureAwait(false)` in our code, but the upstream caller may be synchronously waiting.

## Questions for research

1. Is there a known SSH.NET 2026.0.1.1 (or recent SSH.NET) issue where `SshClient.Dispose()` hangs after `Disconnect()` / after the socket is already closed, especially on Windows? What is the root cause (deadlock in internal receive/session thread, channel close wait, etc.)?
2. What is the correct shutdown/dispose pattern for SSH.NET `SshClient` + `ShellStream` to avoid hangs? Should we call `Disconnect()` at all, or only `Dispose()`? Should we dispose shell stream / cancel read loop in a specific order?
3. Why can `Dispose()` hang after `Disconnect()` has already completed and the socket is disposed? (The logs show socket already disposed, then `Dispose()` enters Disconnect() again and hangs.)
4. Why would our `await Task.WhenAny(Task.Run(client.Dispose), Task.Delay(2s)).ConfigureAwait(false)` not produce the timeout log line, while a separate 30s `await Task.Delay(30s)` watchdog does fire? What execution/context conditions can explain this?
5. What is the safest robust fix for CsSshClient.net: bounded dispose on a dedicated thread (not threadpool), skip `Disconnect()` and only `Dispose()` with timeout, or another pattern? Please provide a concrete C# pattern suitable for .NET 10 / Avalonia UI app shutdown.
6. Should we also avoid double-disconnect (don't call `Disconnect()` before `Dispose()`)? Does SSH.NET `Dispose()` send `SSH_MSG_DISCONNECT` gracefully by itself?
7. Propose additional tools (libraries/progams/etc) that will help with that kind of problems.
8. There is attached dump file, propose athat kinf of information can be added to help with future development.

## Constraints

- Must not block UI shutdown / must not keep process alive with a locked log file.
- Must remain best-effort and never throw from shutdown path.
- We need the session log/DebugLog to remain writable until dispose completes (so "dispose timed out" must be logged if timeout happens).
- .NET 10, C#, Windows primary, Avalonia desktop.
