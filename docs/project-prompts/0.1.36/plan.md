# Implementation Plan: UI Interface Changes & Single-Connection Mode

Source spec: `docs/project-prompts/0.1.36-add-ui-interface-changes.md`

## Overview

PATCH 0.1.35 -> 0.1.36 (MINOR stays 0.1). Six vertical slices: long-only
`--no-tabs` single-connection mode; stretch/fill layout with 16px margins,
centered tab-strip glyphs and Information icon `🛈`; Advanced options popup
(compression / keepalive / proxy / forwarding); bundled OFL font choice
(Inconsolata, JetBrains Mono, Source Code Pro); Information/About dialog with
MSBuild-generated build metadata; Diagnostics second "Connection" tab showing
configured-only session fields. No new NuGet dependencies. Secrets never
persisted. Consolas / Courier New and structured negotiated-connection data are
Non-goals / To Do.

## Architecture Decisions

- CLI stays pure BCL: `--no-tabs` -> `bool NoTabs` on `CommandLineOptions`;
  parser is long-only, `-S`/`--single` remain exit 2. Existing parse ->
  `App.StartupOptions` -> `MainWindowViewModel.ApplyStartupOptions` flow is
  reused; no second bootstrap path.
- `NoTabs` is a view concern: tab strip `Border.IsVisible=false`,
  `NewConnectionTabCommand` disabled, one `QuickConnectView` always present,
  `CloseTabAsync` returns to the form after disconnect instead of re-creating a
  tab. Window close still exits; no implicit exit on disconnect.
- Layout: `QuickConnectView` root grid stretches with `Margin="16"`; no
  `MaxWidth` cap. Fixed-width controls retained only for port (120) and font
  size (80). Tab-strip buttons center content explicitly; glyphs stay `+` 38px
  and `⚕` 24px (existing uncommitted edits, preserved).
- Advanced options are existing non-secret `SessionProfile` fields only.
  Reuse `ForwardSpecParser.TryParse` / `ProxyJumpParser.TryParse` for validation;
  proxy password stays prompt-only (`PromptProxyPasswordAsync`), never in
  `sessions.json` or diagnostics. New-profile compression default changes to
  `zlib@openssh.com`; existing profiles keep their stored value.
- Fonts: embed three SIL OFL 1.1 `.ttf` files plus full license text as
  `EmbeddedResource` in Desktop; `SKTypeface.FromStream` loads/caches typefaces
  in a `FontCatalog` and falls back to the existing hardcoded family chain.
  `SessionProfile.FontFamily` is wired end-to-end (profile -> QuickConnect ->
  Terminal VM -> `TerminalControl.RebuildFont()`). No shaping/ligature work.
- About metadata: single source of truth `Directory.Build.props <Version>`;
  `BeforeCompile` MSBuild target emits a gitignored `BuildInfo.g.cs` in `obj`
  with `Version`, `BuildNumber`, `BuildDate` (UTC ISO). No field that cannot be
  read is shown; no placeholders. GitHub URL from `git remote` =
  `https://github.com/sokol-44/CsSshClient.net`; author from git log =
  `Michał Sokołowski`.
- Diagnostics tab 2 takes a configured-only snapshot of `SessionProfile`
  (no negotiated values, no bound ports, no secrets). Negotiated cipher/KEX
  exist only in `SshNetSession.cs:159-166` debug output and `ForwardingManager`
  is internal; exposing them needs a separate Core/Ssh contract (`docs/todo/
  todo-ui.md`). Tab 2 hidden when no terminal tab is selected.
- One commit per `Tx` immediately on completion, template
  `Milestone 0.1.36 - T[x] <short comment>`; lightweight `v0.1.36` tag on the
  final task commit.

## Task List

### Foundation
- [x] T1: version bump 0.1.35 -> 0.1.36; long-only `--no-tabs` flag + Core parser/options/tests; VM single-form lifecycle + tab-strip suppression
- [x] Checkpoint: build 0 warnings; parser accepts only long form; one form on startup; close/disconnect-to-form verified by tests

### Core Features
- [x] T2: stretch/fill QuickConnect layout (16px), centered tab glyphs, Information button `🛈`; `docs/usage.md` icon + `--no-tabs` docs
- [x] Checkpoint: layout and window chrome build clean; worktree edits preserved and committed with T2
- [x] T3: Advanced options popup (compression / keepalive / proxy + ProxyJump / forward rows), parser validation, profile round-trip, no secrets
- [x] T4: bundle 3 OFL fonts + license texts; font catalog + `FontFamily` wiring + combo; catalog/persistence tests; README + references docs
- [x] Checkpoint: advanced options and font choice work end-to-end; 757/757 tests green excluding 12 missing-artifact fuzz regressions; no proprietary font bundled

### Polish
- [x] T5: About window + VM + generated build metadata; all requested fields when readable, omitted otherwise; external GitHub link
- [x] T6: Diagnostics `TabControl` with Log + Connection tabs; configured-only snapshot; hidden without terminal; tests
- [x] Checkpoint: spec §8 acceptance criteria met; docs synced (`usage.md`, `README.md`, `references.md`, `changelog.md`, `AGENTS.md`, `docs/todo/todo-ui.md`); one commit per task; `git diff --check` clean; tag `v0.1.36` on T6 commit `8d27629`

## Dependency Graph

```
T1 (version + CLI + VM lifecycle)
    |
    v
T2 (layout + tab-strip buttons + Information button)
    |
    +---> T3 (Advanced options popup)
    +---> T5 (About dialog, opened by T2 button)
    |
    v
T4 (font combo in QuickConnect form)
    |
    v
T6 (Diagnostics tab 2; needs stable VM from T1)
```

T2 must land before T3/T4 (same `QuickConnectView.axaml`) and T5 (button
wiring). T6 depends on T1's VM shape. Sequential single-agent execution;
no safe parallelization (shared XAML/VM files).

## Risks and Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| `NoTabs` disconnect loop / auto-connect regression | High | Reuse `CanAutoConnect` only; `CloseTabAsync` returns to form in both modes; VM tests for startup/close/disconnect |
| Uncommitted UI edits overwritten | High | Treat worktree as source truth; T2 preserves `+` 38 / `⚕` 24 and Left/Top edits, commits them with T2 |
| Font license / redistribution | High | Only OFL 1.1 fonts bundled, full license text shipped, reserved names untouched; Consolas/Courier New in Non-goals |
| Native font loading on bare Linux | Medium | Bundle TTFs explicitly; `FontCatalog` caches `SKTypeface.FromStream` result and keeps fallback chain |
| Generated `BuildInfo.g.cs` duplicates / warnings | Medium | Output under `obj`, gitignored; `TreatWarningsAsErrors` honored; build gate in every checkpoint |
| Secrets leaked via Advanced popup / diagnostics | High | Password field absent; persistence allowlist = `SessionProfile` non-secret fields; secret-audit tests |
| Unreadable metadata shown as placeholder | Medium | About VM omits missing fields; connection tab shows configured-only fields |
| Tag-derived version unavailable before tagging | Low | Derive from `$(Version)` (0.1.36); tag created at final commit; note tag caveat in changelog |

## Open Questions

- None. "For any open question do recommended action" (spec footer): no new
  keybinding for About; font combo options fixed to `System default` +
  the three bundled families; About version from `$(Version)` synced with
  `v0.1.36` tag.
- Pre-flight check required (not a blocker): local tags stop at `v0.1.29`
  although `docs/changelog.md` claims `v0.1.35 -> 36dd837`; verify/restore
  before relying on tag-derived data; record result in `docs/changelog.md`.
