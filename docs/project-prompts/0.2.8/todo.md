# 0.2.8 TODO - Glyph render comparison harness (1215)

Source: ../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/ (only scope of this version).
Plan: plan.md. Decisions: implementation-questions-choices.md.

> Scope: only work item 1215 for CsSshClient.net 0.2.8. No unrelated fixes/features.

## T1 - Dependency bump + 1215 font-metric baseline + prompt/docs

- [x] Bump XtermSharp.Net.Avalonia package reference [0.2.6] -> [0.2.7] (src/CsSshClient.Desktop/CsSshClient.Desktop.csproj).
- [x] Confirm 1215 pt->DIP font-metric changes are in scope (PuTTY-style points -> Avalonia DIP at control boundary via TerminalViewModel.PointsToDips); keep existing in-scope changes.
- [x] Update AGENTS dependency note and add commit/tag discipline section.
- [x] Create 0.2.8 prompt/spec/plan/todo/implementation-questions-choices.
- [x] Restore/build confirms XtermSharp.Net.Avalonia 0.2.7 is available (dotnet restore + dotnet build CsSshClient.slnx -c Debug PASS, 0 warnings/errors, 2026-12-16).

## T2 - Desktop glyph harness smoke tests/helper (7C)

- [x] Add initial Desktop glyph harness smoke tests (	ests/CsSshClient.Desktop.Tests/GlyphHarnessSmokeTests.cs): PointsToDips pt->DIP policy + Avalonia headless ASCII/space/box/braille/block/combining/CJK-buffer smokes + hash/ink-compare + skip-safe v3 section integration. (PASS 11/11)
- [x] Add minimal Desktop glyph harness helper (GlyphHarness.cs: ink count/cell ink/ASCII profile/JSON line/artifact PNG save, average hash/Hamming, ink compare).
- [ ] (Deferred) Extend with richer normalized diff/gradient-hash and 5A/5B report fields.
- [ ] (Deferred) Wider golden-grid/codepoint assertions.

## T3 - Glyph audit command/docs (7D) + verification

- [x] Add standalone 	ools/glyph-audit.ps1 (runs targeted glyph harness filter, writes TRX/log under ignored rtifacts/glyph-harness/). Verified PASS 11/11 (2026-12-17).
- [x] Wire glyph-audit into 	ools/dev.ps1 / 	ools/dev-lib/ dispatcher + help (-List + run verified, 2026-12-17).
- [x] Document command in docs/development/dev-commands.md.
- [x] Full CsSshClient.Desktop.Tests suite PASS (144/144, 2026-12-16).
- [x] Linux-rig evidence captured (2026-12-17, pwshdotnet@192.168.0.12, Debian, dotnet 10.0.404): 	ools/run-on-rig.ps1 temp copy overlay; GlyphHarnessSmokeTests PASS (11/11).

## Notes

- XtermSharp.Net 0.2.7 test-side harness already exists in sibling repo (commit/tag 0.2.7); richer comparator/report work duplicates XtermSharp — intentionally deferred.
- Pre-existing dirty pt->DIP changes confirmed 1215 scope (not reverted).
