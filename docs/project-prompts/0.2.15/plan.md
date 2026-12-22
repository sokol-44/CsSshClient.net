# Plan - 0.2.15 Fix CI/release errors and warnings

## Source / scope

- Source: user request (2026-12-22) + `docs/project-prompts/0.2.15-fix-ci-errors-warnings.md`.
- Scope: this version only. Fix all known CI/release errors and warnings (no unrelated fixes/features).

## Known errors / warnings (evidence)

1. **CA2027 (error, breaks build/release/CI on Windows+Linux)**
   - `src/CsSshClient.Desktop/ViewModels/TerminalViewModel.cs:293`
   - `await Task.WhenAny(viewportReady, Task.Delay(TimeSpan.FromMilliseconds(300)));`
   - Analyzer: Task.WhenAny with Task.Delay may result in timer continuing to run after operation completes.
   - Seen in: 51018053727 (release v0.2.14, all platforms), 50889215708 (v0.2.13), 50879753650 (v0.2.12), 51018028961/50889215879 (CI master).

2. **dotnet format whitespace (error, breaks CI Linux format gate)**
   - `src/CsSshClient.Ssh/FileTransferService.cs:165-168` (ctor comment/indent formatting)
   - Reproduced on Linux: `dotnet format CsSshClient.slnx --verify-no-changes` reports 4 WHITESPACE errors.
   - Seen in: 50889215879 (CI master), 51016477584 (arm64 branch CI).

3. **Node.js 20 deprecation warning (warning)**
   - `actions/cache@0057852bfaa89a56745cba8c7296529d2fc39830` (v4.3.0) forces Node 24.
   - Seen in CI/release workflows on ubuntu/windows jobs.
   - Also review other pinned actions in ci.yml/release.yml/vuln-audit.yml for Node-24 compatibility and update SHAs as needed.

4. **Transient (not code, out of scope)**
   - 51018053727 win-x64 git fetch EOF/schannel/RPC failed during checkout (runner/network flake). No code fix.

## Tasks

- T1: Fix CA2027 in `TerminalViewModel.cs` (use timeout with cancellation so delay is cancelled when viewport becomes ready).
- T2: Fix `FileTransferService.cs` formatting so `dotnet format --verify-no-changes` passes on Linux.
- T3: Update workflow action SHAs to Node-24-compatible versions (at least actions/cache; review setup-dotnet/checkout/upload-artifact/download-artifact/gh-release action warnings).
- T4: Verify locally (format/build/tests) and confirm CI/release workflows are green.

## Verification

- `dotnet format CsSshClient.slnx --verify-no-changes`
- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- GitHub Actions CI run green (including Linux format gate and windows build)
- Release dry-run green (all 3 RIDs)

## Risks / notes

- CA2027 fix must not change connect/viewport behavior; keep 300ms wait semantics.
- Action SHA bumps should be minimal and pinned to released tags.
