# Deep Research Question: initial PTY size race (Avalonia terminal control + SSH session)

## Context (self-contained)

This question is about a C# desktop SSH client (CsSshClient.net, .NET 10, Avalonia 12). It uses a
separate terminal library (XtermSharp.Net / XtermSharp.Net.Avalonia, NuGet 0.2.2) which provides:

- `Terminal` (headless VT/xterm engine)
- `TerminalBridge` (adapts engine to an `ITerminalTransport`, exposes `NotifyViewportResized(cols, rows, widthPx, heightPx)`)
- `TerminalControl` (Avalonia control that renders terminal and calls bridge on arrange/resize)
- `ITerminalTransport`:
  - `void Send(ReadOnlySpan<byte> userInput)`
  - `void Resize(int columns, int rows, int widthPixels, int heightPixels)`
  - `event Action<ReadOnlyMemory<byte>>? DataReceived;`
  - `event Action? Disconnected;`

The SSH side implements:
- `ISshSession.ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct)`
- `ISshSession.ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)` (sends SSH window-change / SIGWINCH)

Desktop wiring (simplified):

```csharp
// SessionFactory.Create(profile)
var session = new SshNetSession { HostKeyVerifier = new KnownHostsVerifier(_storage) };
var bridge = new TerminalBridge(new TerminalOptions { Cols = 80, Rows = 24, ... });
bridge.Attach(new SshTerminalTransportAdapter(session)); // adapter forwards Resize -> session.ResizeTerminal
return new SessionBundle(session, bridge, transfer);

// TerminalViewModel ctor
_bundle = factory.Create(profile);
_ = ConnectAsync();

private async Task ConnectAsync() {
    await session.ConnectAsync(_profile, (uint)_bundle.Bridge.Terminal.Cols, (uint)_bundle.Bridge.Terminal.Rows); // currently 80x24
}

// TerminalView (Avalonia UserControl) when DataContext becomes TerminalViewModel
_control = new TerminalControl(vm.Bridge) { FontSize = vm.ZoomFontSize, FontFamily = vm.FontFamily };
host.Children.Add(_control);
// TerminalControl handles arrange; on real arrange it calls bridge.NotifyViewportResized(...)
```

`SshNetSession` currently:

```csharp
public async Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default)
{
    // ... connect TCP/SSH auth/host key ...
    _shellStream = _client.CreateShellStream(profile.TermName, initialColumns, initialRows, 0, 0, ShellBufferSize);
    // start read loop
}

public void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx)
{
    if (columns == 0 || rows == 0) return;
    _shellStream?.ChangeWindowSize(columns, rows, widthPx, heightPx); // dropped if shell not ready
}
```

## Observed problem

On first SSH connect, a TUI app (e.g. `mc`) starts at 80x24 even though the actual terminal window
is larger. Manual window resize fixes it (SIGWINCH reaches app). Evidence shows PuTTY starts at real
size. Root cause: PTY is created with 80x24 because connect happens before the Avalonia
`TerminalControl` is arranged and reports real size.

## XtermSharp.Net 0.2.2 behavior (already fixed in library)

- `TerminalControl` ignores degenerate 0x0/sub-cell arrange passes.
- It resets reported size on attach/detach and invalidates arrange on attach/font-metric change.
- It reports real arranged grid size when a real arrange occurs.
- `TerminalBridge.NotifyViewportResized()` ignores same-size and out-of-range values; on change it
  resizes the engine and calls `_transport?.Resize(cols, rows, widthPx, heightPx)`.
- No new public "viewport generation" API/event was added.

## Constraints

- Do not add/change XtermSharp.Net public API (package is already published; app consumes NuGet).
- Fix must be in CsSshClient.net (Desktop/Ssh layers).
- Must handle races:
  1. PTY ready before first real arrange => initial PTY may be 80x24; a real resize arrives later.
  2. First real arrange before PTY/session ready => resize callback happens while `_shellStream` is null.
- Must not cause resize storms (same-size resize should remain no-op).
- Must work for connect, tab attach, reconnect/reattach, and `--no-tabs` mode.
- Existing headless ViewModel tests construct `TerminalViewModel` without a real Avalonia control;
  they must remain valid (no real arrange occurs in tests).
- Avoid long UI hangs; but a tiny bounded wait (if used) is acceptable.

## Questions for research

1. What is the most robust, low-risk pattern for this architecture to ensure the SSH PTY initial
   size matches the real terminal viewport?
   - Options considered: (a) wait briefly for first real viewport resize before calling
     `ConnectAsync`, with timeout fallback; (b) remember pending resize in `SshNetSession` and
     replay after shell creation; (c) start connect only after control attach/arrange callback;
     (d) make `ConnectAsync` accept a "size provider"/deferred size.
   Which combination is recommended?

2. How should "real viewport ready" be detected without XtermSharp API changes? Is observing the
   transport `Resize(...)` callback sufficient? What about the case where the real size is exactly
   80x24 (bridge suppresses same-size notification)?

3. For race (2), is replaying the last pending window-change after shell creation safe for SSH.NET
   `ShellStream.ChangeWindowSize` and common SSH servers/TUI apps? Any ordering/idempotency caveats?

4. For race (1), if the PTY was created at 80x24 and a correct SIGWINCH arrives shortly after,
   is that sufficient for common TUIs (`mc`, `vim`, `htop`, shells)? If not, how to minimize the
   window where the wrong initial size is visible?

5. What test strategy is recommended for headless .NET/Avalonia VM tests where no real control
   arrange happens? (e.g. fake adapter callback, controllable TCS in SessionBundle, fake session
   recording initial cols/rows.)

6. Any pitfalls with Avalonia layout timing / dispatcher / async VM constructor in this pattern?

## Desired answer format

- Recommended design (concrete, minimal code shape) with rationale.
- Race-by-race handling matrix.
- Test cases to add.
- Risks/regressions to watch.
