# 0.2.40 Plan - SonarQube local CLI + GitHub Actions CI integration

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation). This version covers CsSshClient.net local setup + CI integration only.
- User request (2027-01-01): do local Sonar setup, then add/test GitHub Actions Sonar integration for CsSshClient.net before an actual feature version.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only.
- Local SonarQube CLI hook/binding setup and GitHub Actions SonarCloud CI job.
- No C# product behavior changes.

## Overview

CsSshClient.net already had CI (`build-test` matrix, vuln-audit, release) but no SonarQube analysis. This version wires the existing local `sonar.exe`/SonarQube Cloud project into a repo-local pre-commit secrets scan and an additive CI `sonar-analysis` job (secretless OIDC), then verifies the first live analysis.

## Architecture / risk notes

- Local binding: `.sonar-config.json` is machine/local and gitignored; `sonar link` created it for `sokol-44_CsSshClient.net`.
- Hook: repo-local `tools/hooks/pre-commit` keeps the existing staged-file CRLF normalization, then runs `sonar hook git-pre-commit` (secrets scan). Missing `sonar` prints a warning and does not block commits. `gitleaks` stays manual.
- CI: additive `sonar` job in existing `ci.yml`; `build-test` matrix unchanged. Sonar job runs on `ubuntu-latest`, skips fork PRs, uses minimal permissions (`contents: read`, `id-token: write`) and SHA-pinned actions.
- Scanner: `dotnet-sonarscanner 12.2.0` pinned, `sonar.scanner.scanAll=false`, `dotnet test --collect:"XPlat Code Coverage"` (Coverlet Cobertura) + TRX import, `sonar.qualitygate.wait=true`.
- Automatic Analysis had to be disabled in SonarQube Cloud before CI scanner upload; done for `sokol-44_CsSshClient.net`.
- Risk: TRX overwrite when multiple test projects share one results directory/filename. Fixed by letting each test project write default `TestResults/` and importing `**/TestResults/**/*.trx`.

## Phased tasks

- **T1 - Version prompt setup**: create spec/plan/todo for 0.2.40; record scope/decisions/verification.
- **T2 - Local Sonar setup**: gitignore `.sonar-config.json`; run `sonar link` for `sokol-44_CsSshClient.net`; activate hooks via `tools/dev.ps1 install-hooks`; append `sonar hook git-pre-commit` to `tools/hooks/pre-commit`; update `docs/development/dev-commands.md`; verify hook/secret scan behavior.
- **T3 - GitHub Actions Sonar job + live verification**: add `sonar-analysis` job to `.github/workflows/ci.yml`; disable Automatic Analysis for the project; push and verify CI + SonarCloud; fix TRX import collision; re-verify.
- **T4 - Version bump/docs/tag**: bump `Directory.Build.props` to `0.2.40`; update `docs/changelog.md` and `AGENTS.md`; record evidence; tag `v0.2.40` on the final task commit.

## Verification commands

Run from `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx --no-build
dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic
pwsh -NoProfile -File tools/dev.ps1 check
```

Live CI/Sonar verification:

- GitHub Actions runs green (build-test + sonar-analysis).
- `sonar quality-gate status` reports PASSED for `sokol-44_CsSshClient.net` on `master`.

## Dependencies / handoff

- Local CLI: `sonar.exe` 1.15.0 (already installed/authenticated as `sokol-44`).
- SonarCloud project: `sokol-44_CsSshClient.net` (existing, public).
- GitHub auth: secretless OIDC enabled/bound (no PAT secret used).
- XtermSharp.Net CI Sonar integration is separate follow-up work (different repo/version).

## Outcome / source references

- Status: complete (T1-T4 done; tag `v0.2.40` on final task commit `27f2912`).
- T2 commit: `8efbdff chore(sonar): add local CLI binding ignore and secrets pre-commit hook` (pushed). Local verification: hook exit 0 on clean staged file; fake staged `sqp_...` canary blocked (hook exit 1, masked); direct `sonar analyze secrets` exit 51; clean scan exit 0.
- T3 commits: `a7526ae ci: add SonarQube Cloud analysis job`, `628edbd ci: preserve per-project test result files in Sonar job` (pushed). CI runs: https://github.com/sokol-44/CsSshClient.net/actions/runs/53192577374 (green), https://github.com/sokol-44/CsSshClient.net/actions/runs/53193195001 (green). SonarCloud: QG PASSED, coverage 68.5 / line 70.9 / branch 61.9, tests 512, skipped 1, failures 0, errors 0, ncloc 8428.
- T4: version/docs/changelog/AGENTS updated in this version.

