# 0.1.6 TODO

- [x] T1: TerminalBridge search API (SearchText/FindNext/FindPrevious/ClearSearch, stale invalidation),
      vendor edit OrdinalIgnoreCase, TerminalControl match highlight rendering + ZoomRequested/SearchRequested events
      — commit 30a0a29; 9 TerminalBridgeSearchTests. StepSearch rebuilds stale snapshot preserving position.
- [x] T2: TerminalViewModel search properties/commands, TerminalView search bar (Ctrl+Shift+F toggle,
      Enter/Shift+Enter next/prev, Esc close), status text — commit 0178786.
- [x] T3: Zoom commands (6–72 clamp, reset to profile), persistence via ISessionStorage upsert,
      status-bar size indicator, view wiring — commit 0178786; 7 TerminalSearchZoomTests.
- [x] T4: SessionProfile.KeepAliveInterval/ConnectTimeout, SshNetSession wiring (decompile-verified:
      KeepAliveInterval=Timeout.InfiniteTimeSpan stops timer; EnsureValidTimeout allows -1 ms),
      CLI -o KeepAlive/ConnectTimeout + usage + ToProfile — commits 0178786/aaca610; 14 Core + 7 Ssh tests.
- [x] T5: SessionProfile.AutoReconnect, VM backoff loop (1→30 s cap) + countdown banner + Cancel,
      auth/host-key failure exclusion (IsTrustFailure; trust-stop keeps failure reason visible)
      — commit aaca610; 11 AutoReconnectTests (ReconnectDelay test seam).
- [x] T6: rig keepalive-interval + connect-timeout-override (port 2298) scenarios PASS; full rig run;
      docs/usage.md, README, AGENTS.md, version 0.1.6; Serena memories; commits per part.

## Findings (persisted to AGENTS.md + memories)
- FakeSession.Emit → bridge feed runs on a thread-pool continuation: tests must `await Task.Yield()`
  before polling the buffer, else the poll loop starves the feed (false "2 of 2").
- DebugLog.Level defaults Off: rig scenarios asserting debug2 lines must set Level explicitly.
- `Buffer.Lines[^1]` is the last SCREEN row (often blank), not the newest content row.
- Avalonia 12: TextBox.Watermark obsolete (AVLN5001) → PlaceholderText.
- SshNetSession is IAsyncDisposable only (`await using`, not `using`).

## Appended user directive (2026-11-23)
- [x] Analyze https://sshnet.github.io/SSH.NET/api/Renci.SshNet.Compression.html → SSH.NET 2026.0.1 DOES support
      compression (zlib@openssh.com / zlib; decompile-verified CompressionAlgorithms). Spec drafted:
      `docs/project-prompts/0.1.17-add-compression.md` (supersedes 0.1.3 "Compression=none only" claim).
- [ ] Run 0.1.17 spec as a prompt AFTER remaining 0.1.6–0.1.16 work, BEFORE the final fuzzing pass.
- [ ] Final step (original directive): after ALL specs done, repeat fuzz campaigns (terminal/cli/json/agent),
      fix reported errors in the next version (0.1.18).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.