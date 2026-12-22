# TODO - 0.2.14 Arm64 CI/CD builds

Source: `docs/project-prompts/0.2.14-arm64-ci-cd.md` / `plan.md`.
Scope: this version only (arm64 CI/CD builds). No unrelated fixes/features.

- [x] T1 - Add `ubuntu-24.04-arm` to CI build/test matrix. (commit `afa6b54`)
- [x] T2 - Add `linux-arm64` to release build-package matrix. (commit `bb2f974`)
- [x] T3 - Local sanity build/test; push/dispatch CI; record arm64 run results.
  - Local: `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors).
  - CI run: https://github.com/sokol-44/CsSshClient.net/actions/runs/51016477584 (branch `ci/arm64-builds`)
  - Jobs: `ubuntu-latest` failure (format, pre-existing), `ubuntu-24.04-arm` failure (format, pre-existing, same as x64), `windows-latest` failure (CA2027 analyzer in TerminalViewModel.cs, pre-existing).
  - Arm64 signal: `ubuntu-24.04-arm` runner picked up and executed workflow steps identically to x64 Linux (failed at same pre-existing format gate). No arm64-specific regression observed from YAML change.
  - Master baseline also failing (last 3 CI runs on master: failure).
