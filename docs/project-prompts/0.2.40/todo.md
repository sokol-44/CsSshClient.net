# 0.2.40 Todo - SonarQube local CLI + GitHub Actions CI integration

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation).
- User request (2027-01-01): local Sonar setup + GitHub Actions Sonar integration for CsSshClient.net, tested before an actual feature version.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- CsSshClient.net only. No product C# behavior changes.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.40-sonarqube-local-ci.md`, `docs/project-prompts/0.2.40/plan.md`, `docs/project-prompts/0.2.40/todo.md`; record scope/decisions.
- [x] T2 - Local Sonar setup: add `.sonar-config.json` to `.gitignore`; link local SonarCloud project `sokol-44_CsSshClient.net`; activate `tools/hooks` via `tools/dev.ps1 install-hooks`; append `sonar hook git-pre-commit` to `tools/hooks/pre-commit`; update `docs/development/dev-commands.md`; verify local secret scan/hook behavior.
- [x] T3 - GitHub Actions Sonar job + live verification: add additive `sonar-analysis` job to `.github/workflows/ci.yml` (OIDC, scanner 12.2.0, coverage+TRX, QG wait); disable Automatic Analysis for `sokol-44_CsSshClient.net`; push and verify GitHub Actions + SonarCloud; fix TRX overwrite/import collision; re-verify.
- [x] T4 - Version bump/docs/tag: bump `Directory.Build.props` to `0.2.40`; update `docs/changelog.md` and `AGENTS.md`; run verification commands; record evidence; create tag `v0.2.40` on the final task commit.

## Verification

- [x] `dotnet build CsSshClient.slnx -c Debug` - PASS (2027-01-01, 0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx --no-build` - PASS (2027-01-01, Core 200, Desktop 155, Ssh 156 passed/1 skipped, 0 failed)
- [x] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` - PASS (2027-01-01)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS (2027-01-01)
- [x] Local hook/secret scan: clean staged file hook exit 0; fake staged `sqp_...` canary blocked (hook exit 1, masked); direct `sonar analyze secrets <canary>` exit 51; clean scan exit 0.
- [x] GitHub Actions CI: runs 53192577374 and 53193195001 green (build-test matrix + sonar-analysis). SonarCloud QG PASSED for `sokol-44_CsSshClient.net` master (coverage 68.5, line 70.9, branch 61.9, tests 512, skipped 1, failures 0, errors 0).

## Outcome

- Status: complete (T1-T4 done; tag `v0.2.40` on final task commit `27f2912`).
- Commits: `8efbdff` (T2 local hook/setup), `a7526ae` (T3 CI sonar job), `628edbd` (T3 TRX import fix), final task commit tagged `v0.2.40`.
- Notes: Automatic Analysis disabled for CsSshClient.net before CI scanner runs. XtermSharp.Net Sonar CI/hook/CRLF work remains deferred/separate.

