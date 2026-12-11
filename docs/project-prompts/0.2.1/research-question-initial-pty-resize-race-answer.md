The cleanest, lowest-risk solution combines **Option (b) (a thread-safe pending-viewport latch in `SshNetSession`)** with **Option (d) (late-pulling the latest viewport inside `ConnectAsync` immediately before `CreateShellStream`)** and a **short bounded wait (50 ms) right before `pty-req**`.

Because `TerminalViewModel` starts `ConnectAsync()` immediately while TCP connection, SSH key exchange, host-key verification, and authentication take 80–500+ ms on background threads, Avalonia almost always finishes its first `ArrangeOverride` (1–16 ms) *before* `CreateShellStream` executes. Combining late-pull with a 50 ms pre-`pty-req` wait ensures that even on localhost/LAN connections, the remote PTY is born at the exact real dimensions inside RFC 4254 `pty-req` rather than relying on a post-hoc `SIGWINCH` (which `mc` and initial shell prompts can miss or misrender during startup).

---

## 1. Recommended Design

### Why This Combination Wins Over Options (a) and (c) Alone

* **Why not Option (c) (delaying `ConnectAsync` until `TerminalControl` arranges)?** It couples ViewModel/Session lifecycle to the visual tree, breaks headless `TerminalViewModel` unit tests where no control is ever created, stalls background tabs that haven't been selected yet, and serializes network handshake behind UI layout instead of overlapping them.
* **Why not Option (a) (waiting *before* `ConnectAsync`)?** Waiting *before* TCP/SSH auth adds unnecessary startup latency on every session. Waiting *only* right before `CreateShellStream` (and only if `Resize` hasn't fired yet) costs **0 ms** on normal network connections because layout already completed during SSH authentication.
* **Exact `80x24` Edge Case:** When the real viewport arranges to `80x24`, `XtermSharp.Net` `TerminalBridge` suppresses `ITerminalTransport.Resize` because the engine initialized at `80x24`. With a bounded pre-`pty-req` wait, the wait times out after 50 ms and falls back to `(80, 24)`—which matches the true viewport size.

### Minimal Code Shape (`CsSshClient.net`)

#### A. Viewport Value Type & Adapter Latch (`SshTerminalTransportAdapter.cs`)

Retaining `LastKnownViewport` on the adapter ensures that **reconnects** reuse the already-known dimensions immediately (0 ms wait) even when `TerminalBridge` suppresses a same-size notification on rebind.

```csharp
public readonly record struct TerminalViewport(uint Columns, uint Rows, uint WidthPx, uint HeightPx)
{
    public bool IsValid => Columns > 0 && Rows > 0;
}

public sealed class SshTerminalTransportAdapter : ITerminalTransport
{
    private ISshSession _session;
    private TerminalViewport? _lastKnownViewport;

    public SshTerminalTransportAdapter(ISshSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public TerminalViewport? LastKnownViewport => _lastKnownViewport;

    public void RebindSession(ISshSession newSession)
    {
        _session = newSession ?? throw new ArgumentNullException(nameof(newSession));
        if (_lastKnownViewport is { IsValid: true } vp)
        {
            _session.ResizeTerminal(vp.Columns, vp.Rows, vp.WidthPx, vp.HeightPx);
        }
    }

    public void Resize(int columns, int rows, int widthPixels, int heightPixels)
    {
        if (columns <= 0 || rows <= 0)
            return;

        var vp = new TerminalViewport(
            (uint)columns,
            (uint)rows,
            (uint)Math.Max(0, widthPixels),
            (uint)Math.Max(0, heightPixels));

        _lastKnownViewport = vp;
        _session.ResizeTerminal(vp.Columns, vp.Rows, vp.WidthPx, vp.HeightPx);
    }

    // ... Send, DataReceived, Disconnected ...
}

```

#### B. Thread-Safe Latch, Bounded Pre-PTY Wait & Deduplicated Replay (`SshNetSession.cs`)

Key invariants in `SshNetSession`:

1. `ConnectAsync` uses `.ConfigureAwait(false)` so network/SSH work runs off the Avalonia UI thread and never starves layout.
2. `ResizeTerminal` never drops sizes while `_shellStream == null`; it latches `_latestViewport` and completes `_viewportReadyTcs`.
3. `CreateShellStream` receives both character dimensions **and** pixel dimensions (`WidthPx`, `HeightPx`) so `TIOCGWINSZ` (`ws_xpixel`/`ws_ypixel`) is accurate from frame 1 and doesn't trigger a spurious pixel-only resize later.
4. `ChangeWindowSize` is only sent when `(Columns, Rows)` (or non-zero pixel dimensions) differ from `_appliedViewport`, preventing redundant `SIGWINCH` signals during shell/`mc` initialization.

```csharp
public sealed class SshNetSession : ISshSession
{
    private readonly Lock _syncLock = new();
    private readonly TaskCompletionSource<bool> _viewportReadyTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _initialViewportWait;

    private ShellStream? _shellStream;
    private TerminalViewport? _latestViewport;
    private TerminalViewport? _appliedViewport;

    public SshNetSession(TimeProvider? timeProvider = null, TimeSpan? initialViewportWait = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _initialViewportWait = initialViewportWait ?? TimeSpan.FromMilliseconds(50);
    }

    public async Task ConnectAsync(
        SessionProfile profile,
        uint initialColumns,
        uint initialRows,
        CancellationToken ct = default)
    {
        // 1. Perform TCP connect, SSH handshake, host key check, and auth FIRST.
        // Always use ConfigureAwait(false) so Avalonia's UI thread stays free to arrange TerminalControl.
        await ConnectAndAuthenticateAsync(profile, ct).ConfigureAwait(false);

        // 2. If Avalonia hasn't reported a real viewport yet (e.g., localhost SSH < 16ms),
        // wait briefly so pty-req gets the real size rather than 80x24.
        if (!HasViewport && _initialViewportWait > TimeSpan.Zero)
        {
            await WaitForInitialViewportAsync(ct).ConfigureAwait(false);
        }

        // 3. Atomically snapshot the best available size right before creating the PTY.
        TerminalViewport startSize;
        lock (_syncLock)
        {
            startSize = _latestViewport is { IsValid: true } vp
                ? vp
                : new TerminalViewport(
                    Math.Max(1u, initialColumns),
                    Math.Max(1u, initialRows),
                    0,
                    0);

            _appliedViewport = startSize;
        }

        var stream = CreateShellStreamCore(
            profile.TermName,
            startSize.Columns,
            startSize.Rows,
            startSize.WidthPx,
            startSize.HeightPx,
            ShellBufferSize);

        // 4. Publish _shellStream and close any race window where ResizeTerminal fired
        // while CreateShellStreamCore was executing over the network.
        TerminalViewport? replaySize = null;
        lock (_syncLock)
        {
            _shellStream = stream;
            if (_latestViewport is { IsValid: true } latest && !IsSameGridSize(latest, startSize))
            {
                _appliedViewport = latest;
                replaySize = latest;
            }
        }

        if (replaySize is { } replay)
        {
            SendWindowChangeSafe(stream, replay);
        }

        // Start read loop...
    }

    public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
    {
        if (columns == 0 || rows == 0)
            return;

        var next = new TerminalViewport(columns, rows, widthPx, heightPx);
        ShellStream? streamToNotify = null;

        lock (_syncLock)
        {
            _latestViewport = next;
            _viewportReadyTcs.TrySetResult(true);

            if (_shellStream is not null && (_appliedViewport is null || !IsSameGridSize(next, _appliedViewport.Value)))
            {
                _appliedViewport = next;
                streamToNotify = _shellStream;
            }
        }

        if (streamToNotify is not null)
        {
            SendWindowChangeSafe(streamToNotify, next);
        }
    }

    private bool HasViewport
    {
        get { lock (_syncLock) return _latestViewport is { IsValid: true }; }
    }

    private async Task WaitForInitialViewportAsync(CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(_initialViewportWait, _timeProvider);
            await _viewportReadyTcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Bounded wait elapsed (headless test, hidden background tab, or real 80x24 size).
            // Proceed cleanly with fallback dimensions.
        }
    }

    private static bool IsSameGridSize(TerminalViewport a, TerminalViewport b) =>
        a.Columns == b.Columns && a.Rows == b.Rows && a.WidthPx == b.WidthPx && a.HeightPx == b.HeightPx;

    private static void SendWindowChangeSafe(ShellStream stream, TerminalViewport size)
    {
        try
        {
            stream.ChangeWindowSize(size.Columns, size.Rows, size.WidthPx, size.HeightPx);
        }
        catch (ObjectDisposedException) { }
        catch (SshException) { }
    }

    // Virtual seam for unit testing SshNetSession without a live SSH socket
    protected virtual ShellStream CreateShellStreamCore(
        string termName, uint cols, uint rows, uint widthPx, uint heightPx, int bufferSize) =>
        _client.CreateShellStream(termName, cols, rows, widthPx, heightPx, bufferSize);
}

```

### SSH.NET & TUI Safety Notes (Answers to Q3 & Q4)

* **SSH.NET `ChangeWindowSize` safety:** Under RFC 4254 §6.7, `"window-change"` is sent with `want_reply = false` (asynchronous fire-and-forget on the channel). Sending it outside `_syncLock` (as shown above) avoids lock contention with network I/O, while `try/catch (ObjectDisposedException | SshException)` handles concurrent session teardown cleanly.
* **Why avoiding redundant `ChangeWindowSize` matters:** If `CreateShellStream` already passed `(132, 43)` in `pty-req`, do **not** send `ChangeWindowSize(132, 43)` afterward. A duplicate `SIGWINCH` right as `bash`/`zsh` prints its first prompt or `mc` initializes `SLang`/`ncurses` causes prompt redraw flicker or race conditions inside `mc`'s startup signal handler.

---

## 2. Race-by-Race Handling Matrix

| Scenario / Race Condition | Timeline | Mechanism Activated | PTY Outcome & Resize Count |
| --- | --- | --- | --- |
| **Normal network SSH connect** (UI arranges in ~12 ms, SSH auth takes ~150 ms) | `ResizeTerminal(132,43)` fires while `_shellStream == null` $\rightarrow$ auth completes $\rightarrow$ `CreateShellStream` runs | `_latestViewport` latched; `_viewportReadyTcs` already completed (0 ms wait); `CreateShellStream` pulls `(132,43)` | `pty-req` = `132x43` directly; **0** `window-change` packets needed |
| **Ultra-fast localhost/LAN SSH** (auth completes in ~5 ms before first UI frame) | Auth completes $\rightarrow$ `WaitForInitialViewportAsync` waits up to 50 ms $\rightarrow$ UI arranges at 12 ms | `_viewportReadyTcs` wakes `ConnectAsync` at 12 ms; `CreateShellStream` pulls `(132,43)` | `pty-req` = `132x43` directly; **0** `window-change` packets needed |
| **Race 2b: Resize fires mid-`CreateShellStream**` | `CreateShellStream` starts with `(132,43)` $\rightarrow$ user drags window to `(150,50)` before stream returns | Step 4 post-creation check sees `_latestViewport != _appliedViewport` | `pty-req` = `132x43`, followed by **1** `ChangeWindowSize(150,50)` |
| **Race 1: Slow layout / background tab selected later** | Auth + 50 ms timeout elapse while tab is hidden $\rightarrow$ `pty-req` = `80x24` $\rightarrow$ user clicks tab 3 s later | `TerminalControl` attaches, arranges to `132x43`, calls `Resize` $\rightarrow$ `_shellStream != null` | `pty-req` = `80x24`, then **1** `ChangeWindowSize(132,43)` on tab activation |
| **Real viewport is genuinely `80x24**` | `TerminalControl` arranges to `80x24` $\rightarrow$ `TerminalBridge` suppresses same-size `Resize` | 50 ms timeout expires cleanly; `CreateShellStream` uses fallback `(80,24)` | `pty-req` = `80x24` (exact match); **0** `window-change` packets |
| **Tab detach & reattach (unchanged size)** | Detach resets control; reattach arranges to same `132x43` | `TerminalBridge` suppresses `132x43 -> 132x43`; `_appliedViewport` is already `132x43` | No-op (**0** resize storms) |
| **Tab detach & reattach (window resized while detached)** | Window resized from `132x43` to `160x50` while tab hidden $\rightarrow$ tab reattached | `TerminalControl` arranges to `160x50` $\rightarrow$ `TerminalBridge` notifies `Resize(160,50)` | **1** `ChangeWindowSize(160,50)` |
| **Reconnect / Reattach session** | New `SshNetSession` bound via `adapter.RebindSession(newSession)` | `SshTerminalTransportAdapter` replays `_lastKnownViewport` (`132x43`) immediately | `pty-req` = `132x43` immediately (0 ms wait) |
| **`--no-tabs` startup mode** | `TerminalView` is root window content; arranges on first window frame | Same as normal/localhost connect | `pty-req` = real window grid size |
| **Headless `TerminalViewModel` unit test** | No `TerminalControl` attached; `TimeProvider` advances 50 ms (or `TimeSpan.Zero` configured) | `WaitForInitialViewportAsync` falls back cleanly without hanging | `pty-req` = `80x24` deterministically |

---

## 3. Test Strategy & Test Cases to Add

### Strategy for Headless Tests

* **Use `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`)** in `SshNetSession` tests so the 50 ms bounded wait executes in **0 ms of real wall-clock time** without `Task.Delay` flakiness.
* **Sub-class `SshNetSession` (or extract a 1-method `ISshShellFactory` seam)** in `CsSshClient.Ssh.Tests` so you test the real locking, `TaskCompletionSource`, and deduplication code without opening a TCP socket.
* **Use `Avalonia.Headless.XUnit` (12.1.6) with `xunit.v3` pinned to `3.2.2**` (note: `xunit.v3` 4.x breaks `AvaloniaFactDiscoverer` discovery in Avalonia 12.1.6) for one end-to-end UI layout integration test proving `TerminalView` + `TerminalViewModel` passes real arranged dimensions to `ISshSession`.



### Concrete Test Cases

```csharp
public sealed class SshInitialPtySizeTests
{
    [Fact]
    public async Task Race2_ResizeBeforeShellCreated_UsesRealSizeInInitialPtyReq_WithoutDuplicateSigwinch()
    {
        var fakeTime = new FakeTimeProvider();
        var session = new TestableSshNetSession(fakeTime);

        // Pause inside ConnectAndAuthenticateAsync to simulate in-flight SSH handshake
        var connectTask = session.ConnectAsync(TestProfile(), initialColumns: 80, initialRows: 24);

        // Avalonia arranges while SSH auth is in flight
        session.ResizeTerminal(132, 43, 1056, 688);
        session.CompleteAuth();

        await connectTask;

        Assert.Equal((132u, 43u, 1056u, 688u), session.InitialPtyRequest);
        Assert.Empty(session.WindowChangeCalls); // No redundant SIGWINCH
    }

    [Fact]
    public async Task Race1_FastSshConnect_WaitsBoundedWindowAndCapturesLateArrange()
    {
        var fakeTime = new FakeTimeProvider();
        var session = new TestableSshNetSession(fakeTime, TimeSpan.FromMilliseconds(50));
        session.CompleteAuth(); // Auth already done before ConnectAsync

        var connectTask = session.ConnectAsync(TestProfile(), 80, 24);

        // Simulate Avalonia layout completing 15ms later (within the 50ms budget)
        fakeTime.Advance(TimeSpan.FromMilliseconds(15));
        session.ResizeTerminal(140, 45, 1120, 720);

        await connectTask;

        Assert.Equal((140u, 45u, 1120u, 720u), session.InitialPtyRequest);
        Assert.Empty(session.WindowChangeCalls);
    }

    [Fact]
    public async Task HeadlessOrHiddenTab_TimeoutFallsBackTo80x24_AndLateResizeSendsSigwinchOnce()
    {
        var fakeTime = new FakeTimeProvider();
        var session = new TestableSshNetSession(fakeTime, TimeSpan.FromMilliseconds(50));
        session.CompleteAuth();

        var connectTask = session.ConnectAsync(TestProfile(), 80, 24);

        // No control attached: advance past 50ms timeout
        fakeTime.Advance(TimeSpan.FromMilliseconds(51));
        await connectTask;

        Assert.Equal((80u, 24u, 0u, 0u), session.InitialPtyRequest);

        // User later selects background tab -> control arranges to 120x40
        session.ResizeTerminal(120, 40, 960, 640);
        session.ResizeTerminal(120, 40, 960, 640); // Duplicate must be suppressed

        Assert.Single(session.WindowChangeCalls);
        Assert.Equal((120u, 40u, 960u, 640u), session.WindowChangeCalls[0]);
    }

    [Fact]
    public async Task Reconnect_ReusesCachedViewportFromAdapter_WithZeroWait()
    {
        var fakeTime = new FakeTimeProvider();
        var firstSession = new TestableSshNetSession(fakeTime);
        var adapter = new SshTerminalTransportAdapter(firstSession);

        adapter.Resize(150, 50, 1200, 800);

        // Simulate reconnect with a fresh SshNetSession
        var secondSession = new TestableSshNetSession(fakeTime, TimeSpan.FromMilliseconds(50));
        secondSession.CompleteAuth();
        adapter.RebindSession(secondSession);

        // Completes immediately without advancing FakeTimeProvider
        await secondSession.ConnectAsync(TestProfile(), 80, 24);

        Assert.Equal((150u, 50u, 1200u, 800u), secondSession.InitialPtyRequest);
    }
}

```

---

## 4. Risks, Pitfalls & Helpful Tooling

* **UI Thread Starvation in `ConnectAsync`:** Ensure `SshNetSession.ConnectAsync` uses `.ConfigureAwait(false)` on all awaits and offloads any synchronous SSH.NET socket/handshake calls onto a background thread. If `ConnectAsync` resumes on Avalonia's `SynchronizationContext`, synchronous `CreateShellStream` work will block the UI thread and prevent `TerminalControl.ArrangeOverride` from running during the 50 ms wait window.
* **Fire-and-Forget `_ = ConnectAsync()` in `TerminalViewModel` Constructor:** Link a VM-owned `CancellationTokenSource` (disposed when the tab/window closes) to `ConnectAsync` and catch `OperationCanceledException` inside `ConnectAsync` so closing a tab mid-handshake never produces unobserved task exceptions.
* **Transient Layout Passes:** If a parent `DockPanel` or splitter performs a two-step arrange (e.g., an intermediate width before final window layout), `CreateShellStream` receives pass 1 and `ResizeTerminal` cleanly sends a single `ChangeWindowSize` for pass 2. Keep `_initialViewportWait` short (40–75 ms) so slow/headless environments never feel sluggish.
* **Diagnostic & Verification Tools:**
* **`Microsoft.Extensions.TimeProvider.Testing` (`FakeTimeProvider`):** Deterministically tests timeout vs. pre-timeout viewport arrival in 0 ms without flaky `Task.Delay` waits.
* **Avalonia DevTools (`F12` / `this.AttachDevTools()`):** Inspect `TerminalControl.Bounds` and `VisualRoot.RenderScaling` live at startup to confirm when parent containers finish laying out.


* **Remote PTY Verification (`stty size` / `WINCH` trap):** Connect with a test command or shell snippet running `stty size` immediately on login (before touching the window) to verify that the kernel's initial `TIOCGWINSZ` matches the Avalonia control's grid rather than `24 80`.
