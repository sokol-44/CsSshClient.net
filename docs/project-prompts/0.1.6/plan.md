# Implementation Plan: 0.1.6 — Terminal UX quick wins

Source spec: `docs/project-prompts/0.1.6-add-terminal-ux.md` (user directive: run specs sequentially, no duplicate work).

## Overview
Four features: scrollback search (wire vendored SearchService), font zoom (Ctrl+=/-/0, persisted),
configurable keepalive/connect-timeout (profile + CLI), opt-in auto-reconnect (backoff, never after auth/host-key failure).

## Architecture Decisions
- **Search ownership**: `TerminalBridge` owns a `SearchService` instance (engine ships it unwired). All search
  calls hold `_terminalLock` (same contract as Feed/Resize). Bridge exposes BCL-only result shapes
  (`SearchMatchInfo(int Index, int Total)`) so Desktop VMs never see engine types.
- **Staleness instead of re-search-per-packet**: Feed/Resize/ClearScrollback mark the search snapshot stale
  (highlights hidden); re-search happens on user action (typing/Enter/Shift+Enter). Rebuilding a 5000-line
  snapshot per 16 KB packet would starve the renderer (0.1.5 perf lesson).
- **Vendor edit**: `SearchSnapshot.FindText` culture-sensitive `CurrentCultureIgnoreCase` → `OrdinalIgnoreCase`
  (Turkish-I class bugs; search must be culture-invariant). Commented vendor edit.
- **Scroll-into-view**: `Terminal.ScrollLines(delta)` centers the match; negative scroll sets engine
  `userScrolling=true` so live output does not yank the viewport (spec: don't disturb live cursor).
- **Zoom**: VM property `ZoomFontSize` (clamped 6–72); view applies to `TerminalControl.FontSize`
  (existing metrics-rebuild + SIGWINCH dedup path). Control raises `ZoomRequested(int)` (+1/-1/0=reset);
  view routes to VM commands (MVVM boundary: control cannot reference Desktop).
- **Zoom persistence**: `TerminalViewModel` gains optional `ISessionStorage`; upsert by profile Id only when
  the profile is a saved one. Best-effort (storage failure never blocks zoom).
- **Keepalive/timeout**: `SessionProfile.KeepAliveInterval` (s, default 15, 0=off) + `ConnectTimeout`
  (s, default 10). JSON missing-field → record defaults (backward compatible). SSH.NET disable semantics
  verified via decompile before wiring. CLI whitelist: `KeepAlive`, `ConnectTimeout` (strict int ranges, exit 2).
- **Auto-reconnect**: transport-drop path only (`Disconnected` event fires post-connect; auth/host-key failures
  throw from ConnectAsync and never reach it). Backoff 1,2,4,…cap 30 s with countdown banner + Cancel (CTS).
  Reconnect-attempt failures classified: auth/host-key/cancelled-prompt → stop (manual); transport → continue backoff.
- **Rig deviation (recommended action)**: auto-reconnect is VM-level; RigProbe drives bridge+session (no Avalonia).
  Covered by Desktop unit tests (FakeSession.Drop); rig adds keepalive-honored + connect-timeout-override scenarios.

## Task List
- T1: Bridge search API + vendor OrdinalIgnoreCase edit + renderer match highlights (Terminal)
- T2: Search bar UI + VM commands + Ctrl+Shift+F/Esc/Enter routing (Desktop)
- T3: Font zoom shortcuts + persistence + status-bar indicator (Desktop/Terminal)
- T4: KeepAlive/ConnectTimeout profile + SSH wiring + CLI (Core/Ssh)
- T5: AutoReconnect profile flag + backoff state machine + banner/Cancel (Desktop)
- T6: Rig scenarios, docs (usage/README/AGENTS/gap registers), version 0.1.6, memories

## Risks
| Risk | Mitigation |
| --- | --- |
| Search snapshot cost under flood | stale-flag design; re-search only on user action |
| Wrapped-line match coordinates (fragment Location=-1 newlines) | clamp highlight ranges to viewport cols; tests with wrapped lines |
| SSH.NET keepalive disable semantics | decompile-verify before wiring |
| Auto-reconnect loops on auth failure | failure classification + unit tests |

## Checkpoints
- After T1–T3: build + Terminal/Desktop tests green
- After T4–T5: full suite green
- T6: rig 36+2 green, Release build, commit per part

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.