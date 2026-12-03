# Task Log: 0.1.37 — Fix terminal glyph rendering

Spec: `docs/project-prompts/0.1.37-fix-terminal-glyph-rendering.md`

## T1 — version bump + baseline capture [x]
- [x] `Directory.Build.props`: 0.1.36 -> 0.1.37 (About test expectation synced)
- [x] `TerminalControl.RebuildFont()` logs resolved family/source and cell metrics at diagnostic level 2
- [x] `GlyphRenderTests` feeds the real-host banner into `TerminalBridge`, renders a headless frame and saves a gitignored PNG
- [x] `.gitignore` ignores `tools/.rig/` captures
- Verification: build 0 warnings; 2 focused tests green; baseline PNG inspected (showed 3 tofu boxes per letter)

## T1b — primary root cause: NUL-padded glyph runs [x]
- [x] Found via capture: `NStack.System.Rune.ToString()` returns `"L\0\0\0"`; buffer `Code` values correct
- [x] `TerminalControl` Pass 2 uses `char.ConvertFromUtf32(cell.Code)` instead of `Rune.ToString()`
- [x] Regressions: NUL padding pinned, repeated-glyph cell pixels identical, real-host PNG renders readable text
- Verification: build 0 warnings; focused `GlyphRenderTests` green; committed with `Milestone 0.1.37 - T1b`

## T2 — paint-state hardening [x]
- [x] `DrawGlyphRun` resets `IsStroke`/`StrokeWidth`/`PathEffect` before every `DrawText` and after decorations
- [x] Regression: plain frame after an underlined frame matches the original frame (cursor row excluded)
- Verification: build 0 warnings; focused tests green

## T3 — font validation + Inconsolata default [x]
- [x] `RebuildFont()` rejects empty/no-ASCII faces via `FamilyName`/`GlyphCount`/`ContainsGlyphs("AM")`; walks system chain with rejection logs
- [x] `SessionProfile.FontFamily` and `QuickConnectViewModel` default to bundled Inconsolata; legacy values still map to System default
- [x] Tests: new-profile default; round-trip; About version updated
- Verification: build 0 warnings; full suite green (764/764 excluding 12 pre-existing fuzz-artifact failures)

## T4 — geometry regression [x]
- [x] Wide char occupies two cells and the following ASCII glyph lands in cell 3 with lit pixels
- [x] No positioning rewrite: per-glyph exact cell x retained
- Verification: focused `GlyphRenderTests` green

## T5 — automated live PNG capture [~]
- [x] `tools/RigProbe` gains Avalonia.Headless + Fluent and a `render-png-capture` scenario: agent-only `pwshdotnet@192.168.0.12`, `uname -a`, headless `TerminalControl`, PNG under `tools/.rig/render/`
- [x] `tools/dev-lib/rig.ps1` catalog 49 -> 50; docs `dev-commands.md` / `references.md` synced
- [x] Live scenario PASS on LAN rig and PNG path asserted — completed in 0.1.38 (`docs/project-prompts/0.1.38/todo.md` T2); final human visual check remains the last 0.1.38 step

## Final checkpoint
- [x] `dotnet build CsSshClient.slnx -c Debug` 0 warnings; `dotnet test CsSshClient.slnx --no-build --filter "FullyQualifiedName!~FuzzCrashRegressionTests"` 764/764 green (12 pre-existing fuzz-artifact failures excluded)
- [x] Docs synced (`docs/usage.md`, `docs/changelog.md`, `AGENTS.md`, `docs/references.md`, `docs/development/dev-commands.md`); tag `v0.1.37` on final verification commit
- [x] Headless PNG verified: `tools/.rig/render/baseline-sample.png` renders the real-host banner as readable letters; live PNG visual check deferred with the scenario
