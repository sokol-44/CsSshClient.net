# 0.1.6 TODO

- [ ] T1: TerminalBridge search API (SearchText/FindNext/FindPrevious/ClearSearch, stale invalidation),
      vendor edit OrdinalIgnoreCase, TerminalControl match highlight rendering + ZoomRequested/SearchRequested events
- [ ] T2: TerminalViewModel search properties/commands, TerminalView search bar (Ctrl+Shift+F toggle,
      Enter/Shift+Enter next/prev, Esc close), status text
- [ ] T3: Zoom commands (6–72 clamp, reset to profile), persistence via ISessionStorage upsert,
      status-bar size indicator, view wiring
- [ ] T4: SessionProfile.KeepAliveInterval/ConnectTimeout, SshNetSession wiring (decompile-verified),
      CLI -o KeepAlive/ConnectTimeout + usage + ToProfile
- [ ] T5: SessionProfile.AutoReconnect, VM backoff loop (1→30 s cap) + countdown banner + Cancel,
      auth/host-key failure exclusion
- [ ] T6: Unit tests all layers; rig keepalive + connect-timeout-override scenarios; docs/usage.md,
      README, AGENTS.md, version 0.1.6; Serena memories; commits per part

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.