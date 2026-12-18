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
- [ ] T4 - Validate release packaging via Actions dry-run (`dry_run=true`) and record artifact names/checksum. (Requires push to GitHub + manual workflow dispatch; not executed locally.)
- [ ] T5 - Version-release discipline (when releasing 0.2.9): final verification green, tag last task commit `v0.2.9`, confirm GitHub Release assets/notes; record tag+commit in `docs/changelog.md` per repo workflow.

## Notes

- Arm64 intentionally deferred (top-repo `docs/work-items/20261218-0823-qemu-arm-emulation-speed-linux-rig/`).
- Do not publish NuGet packages.
- Release artifacts are Debug self-contained zips only (win-x64, linux-x64) unless a future work item expands scope.
- Local verification evidence (2026-12-18): format clean; Debug build clean; tests 146/191/152 passed (4 Ssh skipped, pre-existing).
