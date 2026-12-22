# Plan - 0.2.14 Arm64 CI/CD builds

## Source / scope

- Source: user request (2026-12-22) + `docs/project-prompts/0.2.14-arm64-ci-cd.md`.
- Scope: this version only. Add Linux arm64 to CsSshClient.net CI/CD builds (no unrelated fixes/features).

## Tasks

- T1: Add `ubuntu-24.04-arm` to CI matrix (`.github/workflows/ci.yml`) so build/test runs on Linux arm64 natively; keep existing x64 jobs unchanged.
- T2: Add `linux-arm64` to release build-package matrix (`.github/workflows/release.yml`) using `ubuntu-24.04-arm`; keep existing x64 artifacts/naming.
- T3: Verify locally (build/test sanity), push branch, trigger CI via `gh`, record run results.

## Verification

- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- `gh workflow run CI --ref <branch>` / `gh run watch` evidence

## Risks

- `ubuntu-24.04-arm` runner availability/queue time.
- .NET SDK/setup-dotnet behavior on arm64 (should be supported).
- Release dry-run packaging on arm64 may expose RID/publish issues (this is the point of validation).
