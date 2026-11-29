# LightSshClient — AI Coding Agent Instructions

Lightweight PuTTY-inspired SSH client: .NET 10, Avalonia 12, SkiaSharp, XtermSharp (vendored), SSH.NET.

## Current State
- **Milestone 5 complete (all gates 1–5 ticked)**: integration hardening done via `tools/RigProbe` headless live-rig driver (16/16 PASS: password/key/.ppk-v3 auth, wrong-passphrase retry, TOFU first-use/mismatch, SIGWINCH bash+tmux, vim/htop alt-screen, 100k-line flood + Ctrl+C ≤37 ms, vttest, CJK, profile restart roundtrip). Vendor fixes: REP cursor advance/wrap, wcwidth (CJK/combining/NBSP), bisearch off-by-one, spacer Width=0, GetTrimmedLength/TranslateToString. `TerminalBridge` feeds ≤512-byte slices with ~4 ms/frame parse budget → renderer lock wait ≤30 ms during floods. Tests: 122 (19 Ssh + 81 Terminal + 22 Desktop). Remaining known gaps (server-side, not client): keyboard-interactive not offered by rig sshd; esctest needs DECRCRA.
- **Milestone 4 complete**: `Desktop` ships MVVM ViewModels (MainWindow/QuickConnect/Terminal tabs), DI composition root (`App.axaml.cs`), Views (MainWindow tab strip, QuickConnect form + saved sessions, TerminalView with status bar/Disconnect/banner/context menu), HostKeyDialog + SecretPromptDialog, `Services/` factory + dialog ports. `TerminalBridge.ClearScrollback()` added.
- **Milestone 3 complete**: `Terminal` ships vendored XtermSharp (`XtermEngine/` @ 1bed529, NStack.Core 0.12.0), `Input/KeyMapper.cs` (VT100/xterm sequences, DECCKM/DECKPAM, Ctrl/Alt/Shift), `Bridge/TerminalBridge.cs` (locked feed, dirty flag, DSR/DA response routing, resize dedup), `Controls/TerminalControl.cs` (Skia ICustomDrawOperation, 16 ms dirty-flag timer, selection/clipboard, mouse reporting, scrollback).
- **Milestone 2 complete**: `Ssh` implements `SshNetSession` (SSH.NET transport, pooled-buffer read loop, resize), TOFU `KnownHostsVerifier`, keyboard-interactive + lazy password auth, and native OpenSSH/.ppk key loading (SSH.NET 2026.0.1 parses .ppk v2/v3 itself — custom adapter superseded, stashed in `stash/ppk-adapter/`).
- Follow `docs/prompt/0.1.0/05-implementation-roadmap.md` milestones in order; do not scaffold UI before `Core` and `Ssh` compile and pass tests.
- Quick check: `dotnet build LightSshClient.slnx -c Debug` then `dotnet test LightSshClient.slnx --no-build`.

## Detailed Rules (loaded automatically via `opencode.json` `instructions`)
- `.opencode/instructions/output-style.md` — terse machine-to-machine output only: facts, paths, results; zero filler/narration
- `.opencode/instructions/build-and-test.md` — commands, toolchain pins, test quirks
- `.opencode/instructions/architecture.md` — project boundaries, scope exclusions, spec index
- `.opencode/instructions/threading.md` — SSH/terminal/UI thread contract
- `.opencode/instructions/documentation.md` — required docs and comment rules
