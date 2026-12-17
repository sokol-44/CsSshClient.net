# 0.2.8 Implementation Questions / Choices - Glyph render comparison harness (1215)

Source work item: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/` (only scope of this version).
Related: XtermSharp.Net 0.2.7 harness (`XtermSharp.Net/tests/XtermSharp.Net.Avalonia.Tests/GlyphHarness*.cs`).

## 1) Where should CsSshClient Desktop glyph harness logic live?

- [x] **A. Desktop test project only (initial)** — add harness/helpers under `tests/CsSshClient.Desktop.Tests/` (or a small `GlyphHarness/` subfolder) with no production API changes.
- [ ] B. New dedicated test/tool project — separate harness project.
- [ ] C. Production diagnostic command inside Desktop app.

**Recommendation:** A for 0.2.8. Keeps scope small and matches XtermSharp 0.2.7 pattern.

**Comment/Reason:** 

## 2) How to reuse XtermSharp 0.2.7 comparator logic?

- [ ] A. Reference/copy minimal comparator logic into CsSshClient.Desktop.Tests (small, explicit duplication).
- [x] **B. Start with minimal local copy adapted to Desktop seams; consolidate later if duplication grows.**
- [ ] C. Package/shared library now.

**Recommendation:** B. XtermSharp harness is test-internal today; avoid premature packaging.

**Comment/Reason:** 

## 3) What is the Desktop render seam for harness tests?

- [ ] A. Render `TerminalControl` directly in headless Avalonia (closest to Desktop).
- [ ] B. Render through Desktop view/viewmodel composition.
- [x] **C. Prefer TerminalControl + TerminalBridge seam (minimal), mirroring XtermSharp harness; use Desktop-specific seams only when needed.**

**Recommendation:** C. Deterministic and close to real control.

**Comment/Reason:** 

## 4) Font baseline for CsSshClient Desktop harness

- [x] **A. Pin Fixedsys Excelsior (`FSEX301.ttf`) as baseline; record missing-glyph expectations (CJK/emoji).**
- [ ] B. Use system font.
- [ ] C. Bundle/download multiple fonts now.

**Recommendation:** A. Matches 1215/XtermSharp baseline.

**Comment/Reason:** 

## 5) Dev command shape (7D)

- [x] **A. `tools/dev.ps1 glyph-audit` (or `glyph-harness`) runs targeted `dotnet test` filter and stores artifact path in output.**
- [ ] B. Standalone script outside dev.ps1.
- [ ] C. Only document raw `dotnet test` command.

**Recommendation:** A. Fits existing dev-command surface.

**Comment/Reason:** 

## 6) Artifact location

- [x] **A. Ignored `artifacts/glyph-harness/` (or existing ignored artifacts area) for generated PNG/JSON/text reports.**
- [ ] B. Commit generated images.

**Recommendation:** A. Avoid noisy/binary churn.

**Comment/Reason:** 

## 7) Dependency bump handling (XtermSharp 0.2.7)

- [x] **A. Bump csproj to `[0.2.7]` now (requested).**
- [ ] B. Wait for NuGet/package confirmation first.

**Recommendation:** A, but verify restore/build; if package not published, record blocker.

**Comment/Reason:** User requested bump; NuGet availability must be verified during build/restore.
