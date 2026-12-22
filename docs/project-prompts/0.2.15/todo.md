# TODO - 0.2.15 Fix CI/release errors and warnings

Source: `docs/project-prompts/0.2.15-fix-ci-errors-warnings.md` / `plan.md`.
Scope: this version only (CI/release errors/warnings). No unrelated fixes/features.

- [x] T1 - Fix CA2027 in `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs:293` (WaitAsync timeout; no leaked delay timer). (commit `75a4ff6`)
- [x] T2 - Fix `dotnet format` whitespace in `src/CsSshClient.Ssh/FileTransferService.cs:165-168` (Linux verify-no-changes). (commit `c616db6`)
- [x] T3 - Update GitHub Actions pinned SHAs for Node-24-compatible versions (actions/cache v4.3.0 -> v6.1.0) in ci/release/vuln-audit workflows. (commit `326fd58`)
- [x] T4 - Verify format/build/tests locally; bump version/changelog/tag. (this commit)
  - Fixed `AboutViewModelTests` hardcoded version assertion (`v0.2.13` -> `v<semver>` pattern) exposed by version bump.

## Evidence

- Local: `dotnet format CsSshClient.slnx --verify-no-changes` PASS.
- Local: `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors).
- Local: `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 194 passed, Ssh 152 passed/4 skipped, Desktop 146 passed/0 failed).
- Linux format spot-check (rig, dotnet format whitespace --verify-no-changes on FileTransferService.cs): PASS.
- CI: pending push (see GitHub Actions after push/tag).
- Notes: transient win-x64 checkout network flake in run 51018053727 was infra, not code.
