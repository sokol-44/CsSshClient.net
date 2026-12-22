# TODO - 0.2.15 Fix CI/release errors and warnings

Source: `docs/project-prompts/0.2.15-fix-ci-errors-warnings.md` / `plan.md`.
Scope: this version only (CI/release errors/warnings). No unrelated fixes/features.

- [ ] T1 - Fix CA2027 in `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs:293` (cancel timeout when viewport ready).
- [ ] T2 - Fix `dotnet format` whitespace in `src/CsSshClient.Ssh/FileTransferService.cs:165-168` (Linux verify-no-changes).
- [ ] T3 - Update GitHub Actions pinned SHAs for Node-24-compatible versions (cache; review others) in ci/release/vuln-audit workflows.
- [ ] T4 - Verify format/build/tests locally and confirm CI/release runs green; record evidence.

## Evidence (to fill)

- CI:
- Release dry-run:
- Notes:
