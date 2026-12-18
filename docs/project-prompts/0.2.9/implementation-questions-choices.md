# 0.2.9 - Implementation questions / choices (CI/CD)

Source: user request (2026-12-18). Decisions confirmed in planning chat before implementation.
Scope: this work item is the only scope of this version (no unrelated fixes/features).

## Decisions

### Q1. Target RIDs / platforms
- Context: Release should produce app zips for Windows/Linux (debug) similar to XtermSharp release flow, but as desktop binaries (no NuGet).
- Options:
  - [x] `win-x64` + `linux-x64` only (initial).
  - [ ] Include `linux-arm64` / `win-arm64` now.
  - [ ] Include macOS.
- Recommendation/impact: x64 only matches available test hardware; keeps matrix small. arm64 deferred pending QEMU speed/fitness research.
- Selected: `win-x64` + `linux-x64` only.
- Comment/Reason: No arm64 hardware for testing. arm64 deferred as separate top-repo work item `docs/work-items/20261218-0823-qemu-arm-emulation-speed-linux-rig/` (QEMU arm emulation speed on Linux rig).

### Q2. Publish mode
- Context: Desktop app can be published self-contained or framework-dependent.
- Options:
  - [x] Self-contained (`dotnet publish --self-contained`).
  - [ ] Framework-dependent.
  - [ ] Single-file.
- Recommendation/impact: Self-contained matches existing `tools/dev.ps1` build/publish behavior and runs without a preinstalled .NET runtime.
- Selected: Self-contained.
- Comment/Reason: Matches existing dev.ps1 publish shape; easier for users.

### Q3. "Debug" meaning
- Context: User requested debug builds in release zips for now.
- Options:
  - [x] `-c Debug` configuration (no optimizations, debug symbols/PDBs as produced).
  - [ ] `Release` configuration with debug symbols.
- Recommendation/impact: `Debug` matches current repo convention (`just build`/quick check) and explicit request.
- Selected: `-c Debug`.
- Comment/Reason: Confirmed by user; aligns with "debug only for now".

### Q4. CI build/test configuration
- Context: XtermSharp CI uses Release; CsSshClient local convention uses Debug.
- Options:
  - [x] Debug only.
  - [ ] Release only.
  - [ ] Matrix Debug + Release.
- Recommendation/impact: Debug aligns with repo quick check and debug-only release posture; easy to extend later.
- Selected: Debug only.
- Comment/Reason: Confirmed by user (Q4: Debug only).

### Q5. SDK version / pinning
- Context: XtermSharp pins exact SDK; CsSshClient has no `global.json`.
- Options:
  - [x] Float `10.0.x` in workflows.
  - [ ] Pin exact SDK version.
  - [ ] Add `global.json` as single source of truth.
- Recommendation/impact: Floating `10.0.x` reduces maintenance; less reproducible than exact pin.
- Selected: Float `10.0.x`.
- Comment/Reason: Confirmed by user (Q5: float 10.0.x). No `global.json` added as part of this decision.

### Q6. Test gate before release packaging
- Context: XtermSharp builds/tests before pack/publish.
- Options:
  - [x] Yes, run restore/build/test before publish/zip/release.
  - [ ] No, package without tests.
- Recommendation/impact: Prevents publishing broken artifacts.
- Selected: Yes, gate on tests.
- Comment/Reason: Confirmed by user.

### Q7. Tag / version guard
- Context: CsSshClient version is manual in `Directory.Build.props` (not MinVer).
- Options:
  - [x] Fail release if tag `vX.Y.Z` does not match `<Version>` in `Directory.Build.props`.
  - [ ] No guard.
- Recommendation/impact: Prevents mismatched release/tag/version metadata.
- Selected: Yes, enforce tag == `v<Version>`.
- Comment/Reason: Confirmed by user; important because versioning is manual.

### Q8. Zip naming convention
- Context: Release assets need clear, consistent names.
- Options:
  - [x] `CsSshClient-<tag>-<rid>-debug.zip` (e.g. `CsSshClient-v0.2.9-linux-x64-debug.zip`).
  - [ ] Other scheme.
- Recommendation/impact: Includes product, tag, RID, and config; easy to extend.
- Selected: `CsSshClient-<tag>-<rid>-debug.zip`.
- Comment/Reason: Confirmed by user.

### Q9. SHA256 checksums
- Context: Release downloads benefit from integrity checks.
- Options:
  - [x] Include `SHA256SUMS.txt` in GitHub Release assets.
  - [ ] No checksum file.
- Recommendation/impact: Low effort, standard practice.
- Selected: Yes, include `SHA256SUMS.txt`.
- Comment/Reason: Confirmed by user.

### Q10. Formatting gate in CI
- Context: XtermSharp verifies formatting on Linux; CsSshClient currently has no formatter/CI gate.
- Options:
  - [x] Add `dotnet format CsSshClient.slnx --verify-no-changes` on Linux in CI.
  - [ ] Defer formatting gate.
- Recommendation/impact: Improves consistency; may require one-time formatting cleanup to pass.
- Selected: Yes, add format gate (Linux).
- Comment/Reason: Confirmed by user. Implementation may include a minimal formatting-only commit if needed.

### Q11. CI branch
- Context: XtermSharp uses `main`; CsSshClient default branch is `master`.
- Options:
  - [x] `master`.
  - [ ] `main`.
- Recommendation/impact: Must match actual repo default branch.
- Selected: `master`.
- Comment/Reason: Confirmed by user; matches `origin` HEAD/branch.

### Q12. Release notes source
- Context: User requested release description auto-filled with commits/changes.
- Options:
  - [x] GitHub `--generate-notes` (commits/PRs since previous tag) is sufficient.
  - [ ] Also extract/prepend matching section from `docs/changelog.md`.
- Recommendation/impact: `--generate-notes` is the same mechanism as XtermSharp and satisfies requirement with low complexity.
- Selected: `--generate-notes` sufficient.
- Comment/Reason: Confirmed by user.

### Q13. Nice-to-haves included now
- Context: Candidate extras identified during planning.
- Options:
  - [x] Include all: (1) SHA256 checksums, (2) tag/version guard, (3) format gate, (4) NuGet cache, (5) CI concurrency cancel-in-progress, (6) SDK pin/global.json consideration (resolved as float 10.0.x), (7) extensible RID/config matrix, (8) retention+naming, (9) release dry-run (`workflow_dispatch`), (10) scheduled vuln-audit workflow.
  - [ ] Include subset only.
- Recommendation/impact: All are low-risk and improve operability.
- Selected: All included (with Q5 resolved to float `10.0.x`, no global.json).
- Comment/Reason: Confirmed by user ("Nice-to-have: all"). Global.json not added because Q5 chose floating `10.0.x`.
