# 0.2.9 TODO - CI/CD release workflow

Source: user request (2026-12-18), CI/CD flow for CsSshClient.net similar to XtermSharp.Net (no NuGet; debug self-contained win-x64/linux-x64 zips; release notes auto via `--generate-notes`).

**Scope (only scope of this version):** this work item is the only scope of this version. No unrelated fixes/features.

## Checklist

- [x] T1 - Add `.github/workflows/ci.yml` (master push/PR + workflow_dispatch; ubuntu+windows matrix; Debug build+test; Linux `dotnet format --verify-no-changes`; NuGet cache; concurrency; pinned actions; minimal permissions; TRX artifacts).
- [x] T1 - If format gate fails on existing code, apply minimal formatting-only fix required to pass (scope-limited).
- [x] T2 - Add `.github/workflows/release.yml` (tag `v*` + dry-run workflow_dispatch; build+test gate; publish Debug self-contained `win-x64`/`linux-x64`; zip `CsSshClient-<tag>-<rid>-debug.zip`; `SHA256SUMS.txt`; `gh release create --verify-tag --generate-notes`; prerelease on `-`; tag==Version guard).
- [x] T3 - Add `.github/workflows/vuln-audit.yml` (weekly schedule + workflow_dispatch; `dotnet list package --vulnerable --include-transitive`).
- [x] T4 - Verify locally: `dotnet format CsSshClient.slnx --verify-no-changes` (pass); `dotnet build CsSshClient.slnx -c Debug` (0 warnings/0 errors); `dotnet test CsSshClient.slnx -c Debug --no-build` (Desktop 146 pass, Core 191 pass, Ssh 152 pass / 4 skipped).
- [x] T4 - Review workflow YAML (SHAs pinned, `permissions: {}`, no persisted creds, correct paths/branch/tag/RID/config/names).
- [x] T4 - Validate release packaging via Actions dry-run (`dry_run=true`) and record artifact names/checksum.
- [x] T5 - Version-release discipline (when releasing 0.2.9): final verification green, bump version/changelog, tag last release-prep commit `v0.2.9`, confirm GitHub Release assets/notes; record tag+commit in `docs/changelog.md` per repo workflow.

## Notes

- Arm64 intentionally deferred (top-repo `docs/work-items/20261218-0823-qemu-arm-emulation-speed-linux-rig/`).
- Do not publish NuGet packages.
- Release artifacts are Debug self-contained zips only (win-x64, linux-x64) unless a future work item expands scope.
- Local verification evidence (2026-12-18): format clean; Debug build clean; tests 146/191/152 passed (4 Ssh skipped, pre-existing).
- Actions dry-run evidence (2026-12-18): https://github.com/sokol-44/CsSshClient.net/actions/runs/50251225411 (`release.yml`, dispatch `dry_run=true`, ref `master`, resolved tag `v0.2.6`) — success. Jobs: Build & package (linux-x64) ✅, Build & package (win-x64) ✅, Create GitHub Release skipped (expected). Artifacts: `release-linux-x64` -> `CsSshClient-v0.2.6-linux-x64-debug.zip` (50,931,993 bytes, SHA256 `1EC9045D419F4224D37E9A26D880B0087D426FB9FEEF528C3BE6B28A1689DCCE`); `release-win-x64` -> `CsSshClient-v0.2.6-win-x64-debug.zip` (81,323,061 bytes, SHA256 `638C5C3BC82E1A27FEC0B7120C26E1CA2ACF5BEB870F1077406EBDF31071D0F3`). Note: `SHA256SUMS.txt` is generated in the `github-release` job (skipped on dry-run); real tag push will attach it.
- Release evidence (2026-12-18): tag `v0.2.9` -> `f6837f4` (moved once from `fd57417` to include release-fix `Milestone 0.2.9 - T5 fix AboutViewModel version test for 0.2.9`). Release run https://github.com/sokol-44/CsSshClient.net/actions/runs/50277501482 (tag push) success: Build & package linux-x64 ✅, win-x64 ✅, Create GitHub Release ✅. GitHub Release https://github.com/sokol-44/CsSshClient.net/releases/tag/v0.2.9 assets: `CsSshClient-v0.2.9-linux-x64-debug.zip`, `CsSshClient-v0.2.9-win-x64-debug.zip`, `SHA256SUMS.txt` (auto-notes). Prior tag-push run 50276677362 failed on hardcoded AboutViewModel version test; fixed before re-tagging.
