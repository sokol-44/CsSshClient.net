# 00 — Architecture, Dependency Boundaries & Threading Model

## 1. Solution Topology & Dependency Graph

The solution enforces a strict directed acyclic graph (DAG) with all dependencies pointing downward toward `LightSshClient.Core`.

```text
                  +---------------------------+
                  |  LightSshClient.Desktop   |  <-- Composition Root (DI, MVVM, Views)
                  +---------------------------+
                     /          |          \
                    v           v           v
+--------------------+  +---------------+  +--------------------+
| LightSshClient.Ssh |  |     Core      |  | LightSshClient.    |
| (SSH.NET, .ppk)    |  | (Abstractions,|  | Terminal (Avalonia,|
+--------------------+  |  DTOs, JSON)  |  | SkiaSharp, Xterm)  |
         \              +---------------+           /
          \-------------------->^<-----------------/

```

### Project Reference Matrix

| Project | Allowed Project References | Allowed NuGet Packages | Forbidden Dependencies |
| --- | --- | --- | --- |
| **`LightSshClient.Core`** | *None* | *None* (BCL only) | `Avalonia`, `SkiaSharp`, `SSH.NET`, `CommunityToolkit.Mvvm` |
| **`LightSshClient.Ssh`** | `LightSshClient.Core` | `SSH.NET` (`>= 2024.2.0`) | `Avalonia`, `SkiaSharp`, `LightSshClient.Terminal` |
| **`LightSshClient.Terminal`** | `LightSshClient.Core` | `Avalonia`, `Avalonia.Skia` | `SSH.NET`, `LightSshClient.Ssh` |
| **`LightSshClient.Desktop`** | `Core`, `Ssh`, `Terminal` | `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `CommunityToolkit.Mvvm`, `Microsoft.Extensions.DependencyInjection` | Direct `XtermSharp` buffer manipulation inside Views |

---

## 2. Composition Root & Dependency Injection (`Program.cs`)

Register services in `LightSshClient.Desktop/Program.cs` using `Microsoft.Extensions.DependencyInjection`:

* **Singletons:**
* `ISessionStorage` → `JsonSessionStorage` (manages `sessions.json` and `known_hosts` on disk).
* `IHostKeyVerifier` → `KnownHostsVerifier` (thread-safe in-memory cache + disk persistence).
* `MainWindowViewModel` (root navigation state).


* **Transient / Factory-Scoped (per active tab/connection):**
* `ISshSession` → `SshNetSession` (each tab owns a distinct `ISshSession` instance and disposes it when closed).
* `TerminalViewModel` (receives a newly resolved `ISshSession` via factory `Func<ISshSession>`).



---

## 3. Concurrency & Thread-Safety Boundaries

Because network I/O and UI rendering run concurrently, AI agents MUST adhere to these three thread boundaries:

1. **Network Read Thread (`LightSshClient.Ssh`):**
* `SshNetSession` runs an asynchronous background loop (`Task.Run`) reading chunks from `ShellStream.ReadAsync(...)` using a pooled buffer (`ArrayPool<byte>.Shared`).
* Incoming bytes are dispatched synchronously via `ISshSession.DataReceived` as `ReadOnlyMemory<byte>` (valid only for the duration of the callback).


2. **Terminal Buffer Synchronization (`LightSshClient.Terminal`):**
* `XtermSharp` (`Terminal` instance) is **not** thread-safe by default.
* `TerminalBridge` MUST acquire an exclusive `Lock` (`System.Threading.Lock` in .NET 9+) whenever writing incoming SSH bytes (`terminal.Feed(...)`), resizing (`terminal.Resize(...)`), or reading cell rows during the SkiaSharp render pass.
* Hold the lock strictly for in-memory buffer mutations/reads — **never** await network calls or perform file I/O inside the terminal lock.


3. **UI & Render Thread (`Avalonia UI`):**
* `TerminalBridge` marks a volatile `bool _isDirty` flag after feeding bytes into `XtermSharp`.
* A `DispatcherTimer` running at **16 ms (~60 FPS)** on the Avalonia UI thread checks `_isDirty`; if `true`, it clears the flag and calls `TerminalControl.InvalidateVisual()`.
* Never call `Dispatcher.UIThread.Post` per incoming TCP packet; batching via the 60 FPS timer prevents UI thread starvation during high-throughput output (`cat`, `yes`, compilation logs).



---

## 4. Error Handling & Lifecycle Rules

* **Disconnection Propagation:** Unexpected socket drops or server disconnects inside `SshNetSession` must catch `SshException` / `SocketException`, transition `IsConnected` to `false`, and invoke `ISshSession.Disconnected` with a human-readable reason.
* **Deterministic Cleanup:** Closing a terminal tab or exiting the application must call `await session.DisposeAsync()`, cancelling the read `CancellationTokenSource` before disposing `ShellStream` and `SshClient` to prevent `ObjectDisposedException` races.