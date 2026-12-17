# 0.2.8 Plan - Glyph render comparison harness (1215, CsSshClient.net)

Version: CsSshClient.net 0.2.8 (test/harness tooling for glyph rendering comparison).
Current shipped version at plan time: 0.2.6 (`Directory.Build.props`).
Source work item: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/` (only scope of this version).

## Scope (only scope of this version)

- Work item 1215 only for CsSshClient.net.
- Deliverables in this repo: dependency bump to XtermSharp.Net 0.2.7 + Desktop-side glyph harness/tests/dev-command wiring evidence.
- No unrelated fixes/features, no SSH/protocol/UI feature work outside 1215.

## Goal

Provide a CsSshClient.net Desktop-side, agent-runnable glyph comparison harness that reuses the 1215 decisions (structural-first, normalized ink metrics, JSON+human summary, deterministic fixtures) and the XtermSharp.Net 0.2.7 baseline.

## Inputs / constraints

- 1215 decisions: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/implementation-choices.md` (1A,2A/2B,3A-D,4A-F,5A-D,6A-C,7A+B,8A).
- XtermSharp.Net 0.2.7 provides test-side harness (`GlyphHarness/GlyphFixtures/GlyphHarnessTests`) in XtermSharp repo; CsSshClient consumes NuGet package `[0.2.7]` for the control/engine.
- Fixture policy: deterministic, no rig/host-specific banner strings (use generated fixtures / lorem_v3 slices where appropriate).
- Font-size metric: PuTTY-style points at app boundary (`dip = pt * 96 / 72`); comparisons normalize DIP/pt/cell metrics.
- Desktop tests use Avalonia headless xUnit (`[AvaloniaFact]`, `UseSkia` + `UseHeadlessDrawing=false`) — compatible with bitmap capture.

## Plan

### A. Dependency / baseline

- [x] Bump `XtermSharp.Net.Avalonia` NuGet dependency `[0.2.6]` -> `[0.2.7]`.
- [x] Update `AGENTS.md` dependency reference.
- [x] Confirm restore/build with 0.2.7 package (NuGet available). Evidence: `dotnet restore CsSshClient.slnx` OK; `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors, 2026-12-16).

### B. Desktop harness/tests (7C)

- [ ] Add a small Desktop glyph harness test/helper (Skia capture + normalized metrics/report) following 1215 schema.
- [ ] Reuse deterministic fixture cases (ASCII/box/block/braille/space/combining marker + generated v3 slices) with pinned font where possible.
- [ ] Assert structural invariants first (ink bounds, missing-glyph/fallback, cell metrics) then normalized image metrics.
- [ ] Keep tests skip-safe when required external fixtures/fonts/artifacts are absent.

### C. Dev-command wiring (7D)

- [ ] Add `glyph-audit` (or equivalent) command path in `tools/dev.ps1` / `tools/dev-lib/` to run targeted glyph harness tests / emit artifacts.
- [ ] Document command in `docs/development/dev-commands.md` (and `-List`/help behavior) per existing convention.
- [ ] Ensure command is safe/non-destructive and writes artifacts under ignored `artifacts/` or `tools/.analysis/`.

### D. Evidence / verification

- [ ] `dotnet build CsSshClient.slnx -c Debug` passes.
- [ ] Targeted Desktop glyph tests pass on Windows.
- [ ] Linux-rig evidence recorded when runnable (optional follow-up; use `tools/run-on-rig.ps1`).
- [ ] Record outcomes in this plan/todo.

## Risks / notes

- XtermSharp.Net 0.2.7 is tagged in source repo; NuGet package availability must be confirmed for CsSshClient restore/build.
- Desktop test harness should not duplicate XtermSharp engine internals; prefer rendering through TerminalControl/bridge seams used by Desktop.
- Font availability differs across OS; pin font file or skip with explicit reason.

## Outcome / evidence

- 2026-12-16: dependency bumped to `XtermSharp.Net.Avalonia [0.2.7]`; version prompt structure created.
- 2026-12-16: pre-existing dirty pt->DIP font-metric changes inspected (`SessionProfile.cs`, `QuickConnectViewModel.cs`, `TerminalViewModel.cs`, `TerminalView.axaml.cs`) — confirmed 1215 scope (PuTTY-style points, 96/72 DIP conversion at control boundary); not reverted.
- 2026-12-16: `dotnet restore CsSshClient.slnx` + `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings/errors). NuGet package 0.2.7 confirmed available.
- 2026-12-16: added `tests/CsSshClient.Desktop.Tests/GlyphHarnessSmokeTests.cs` (PointsToDips + headless ASCII ink + space-vs-A) — PASS 3/3. Added standalone `tools/glyph-audit.ps1`.
- Remaining: fuller Desktop harness/report/fixtures (7C), optional dev.ps1 dispatcher wiring + docs (7D), Linux-rig evidence.
