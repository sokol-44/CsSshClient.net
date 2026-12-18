# 0.2.9 Plan - CI/CD release workflow

## Source / scope

- Source: user request (2026-12-18) to plan/implement CI/CD for CsSshClient.net similar to XtermSharp.Net, adapted for desktop app release zips (no NuGet).
- Reference: `XtermSharp.Net/.github/workflows/ci.yml`, `XtermSharp.Net/.github/workflows/release.yml`.
- Related deferred item (out of scope): top-repo `docs/work-items/20261218-0823-qemu-arm-emulation-speed-linux-rig/`.
- **Scope (only scope of this version):** this work item is the only scope of this version. No unrelated fixes/features, no product-code behavior changes, no NuGet publishing, no arm64/macOS/signing.

## Overview

Add GitHub Actions workflows in `CsSshClient.net/.github/workflows/`:

1. `ci.yml` - build/test/format gate on `master` (push/PR) and `workflow_dispatch`.
2. `release.yml` - tag `v*` (and dry-run dispatch) builds Debug self-contained `win-x64`/`linux-x64` zips, tests before packaging, emits `SHA256SUMS.txt`, creates GitHub Release with `--generate-notes`.
3. `vuln-audit.yml` - scheduled/dispatch dependency vulnerability audit.

Design follows XtermSharp conventions: `permissions: {}` default, SHA-pinned actions, `persist-credentials: false`, minimal per-job permissions.

## Confirmed decisions (summary)

- RIDs: `win-x64`, `linux-x64` only.
- Publish: `dotnet publish src/CsSshClient.Desktop/CsSshClient.Desktop.csproj -c Debug -r <rid> --self-contained -o artifacts/publish/<rid>`.
- CI config: Debug only; tests gate CI and release.
- SDK: float `10.0.x` (`actions/setup-dotnet`), NuGet cache via `actions/cache` keyed on csproj/props (no lock files).
- Format gate: `dotnet format CsSshClient.slnx --verify-no-changes --no-restore` on Linux CI.
- Branch: `master`. Tag pattern: `v*`.
- Release guard: fail if tag != `v<Directory.Build.props Version>`.
- Asset naming: `CsSshClient-<tag>-<rid>-debug.zip` + `SHA256SUMS.txt`.
- Release notes: `gh release create --verify-tag --generate-notes --title <tag>` (+ `--prerelease` when tag contains `-`).
- Nice-to-haves included: checksums, version guard, format gate, NuGet cache, CI concurrency, extensible matrix, retention+naming, release dry-run, scheduled vuln audit.

## Phases / tasks

### T1 - CI workflow (`.github/workflows/ci.yml`)

- Add workflow with triggers `push`/`pull_request` to `master`, `workflow_dispatch`.
- Add concurrency group `${{ github.workflow }}-${{ github.ref }}` with `cancel-in-progress: true`.
- Matrix: `ubuntu-latest`, `windows-latest`; `fail-fast: false`; `permissions: contents: read`.
- Steps: checkout (SHA, no persisted creds) -> setup-dotnet `10.0.x` -> NuGet cache -> restore -> format check (Linux only) -> build Debug -> test Debug (`--no-build`, trx logger) -> upload test results (always, 7 days).
- Risk: format gate may fail until codebase is formatted; if needed do a one-time formatting commit as part of this task/PR (scope-limited to formatting required by gate).

### T2 - Release workflow (`.github/workflows/release.yml`)

- Triggers: `push` tags `v*`; `workflow_dispatch` with `dry_run` boolean (default false) and `tag` string input for dry-run naming.
- Job `build-package` (matrix ubuntu/win x64, `contents: read`): checkout -> setup-dotnet -> cache -> resolve/validate tag vs `Directory.Build.props` Version -> restore -> build Debug -> test Debug -> publish self-contained Debug -> zip per RID -> upload zip artifact (7 days).
- Job `github-release` (`needs: build-package`, `contents: write`, skipped when dry_run): download artifacts -> generate `SHA256SUMS.txt` -> `gh release create --verify-tag --generate-notes` (prerelease when tag contains `-`) attaching zips + checksum.
- Ensure Linux zip preserves exec bits (zip created on Linux runner).
- Dry-run path: runs build-package only, no GitHub Release.

### T3 - Vulnerability audit workflow (`.github/workflows/vuln-audit.yml`)

- Triggers: weekly `schedule` + `workflow_dispatch`.
- Ubuntu job (`contents: read`): checkout -> setup-dotnet 10.0.x -> restore -> `dotnet list CsSshClient.slnx package --vulnerable --include-transitive` (fail on findings). Optionally emit report artifact; keep simple.

### T4 - Verification / docs touch-up (only if required by gate)

- Run local verification commands.
- If `dotnet format --verify-no-changes` fails, apply formatting (minimal, mechanical) so CI gate passes.
- Confirm workflows reference correct solution/project paths and RID/config.
- Update `docs/changelog.md` / version metadata only as required by normal release process for 0.2.9 (do not mix unrelated changes).

## Verification

- `dotnet format CsSshClient.slnx --verify-no-changes`
- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- Review workflow YAML for: pinned SHAs, `permissions: {}`, `persist-credentials: false`, correct `master`/`v*` filters, correct publish command/RID/config/zip names.
- GitHub Actions dry-run (`workflow_dispatch`, `dry_run=true`) validates packaging.
- Real tag `v0.2.9` (when version is released) validates end-to-end release creation.

## Risks / notes

- `dotnet format` gate is new for this repo (AGENTS currently states no formatter/linter/CI); may require initial formatting pass.
- `setup-dotnet` built-in NuGet cache requires lock files; use explicit `actions/cache` instead.
- Self-contained publish size is large but matches existing dev.ps1 behavior and requirement.
- Arm64 deferred (top-repo work item 20261218-0823).

## Outcome / handoff

- Workflows committed in `CsSshClient.net/.github/workflows/`.
- Dry-run evidence (artifact names) recorded in todo/PR notes.
- Tag/release performed per normal version release discipline (separate, explicit).
