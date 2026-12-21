# 0.2.12 TODO - Linux test parity / cross-platform reliability closure (1206)

Source work item: `../../../../docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (1206).
Scope rule (required): **this project item (1206) is the only scope of this version.** No unrelated fixes/features.

Plan: `plan.md`. Decisions: `implementation-questions-choices.md`. Top-level spec: `../0.2.12-linux-test-parity-1206-closure.md`.

## T0 - Scope / decision lock

- [x] Create version prompt structure (`0.2.12-linux-test-parity-1206-closure.md`, `0.2.12/plan.md`, `0.2.12/todo.md`, `0.2.12/implementation-questions-choices.md`).
- [x] Confirm D1 (0600 dump/log file mode hardening included?). Selected D1-A.
- [x] Confirm D2 (XtermEscapeSequenceRunner: fix in-place vs de-scope). Selected D2-A.
- [x] Confirm D3 ("full filtered Linux rig suite" definition / evidence bar). Selected D3-A.
- [x] Confirm D4 (version number 0.2.12). Selected D4-A.

## T1 - Dump/log file mode 0600 hardening (if D1=yes)

- [x] Audit diagnostic file-creation paths (`DumpAndExitService`, `DebugLog`, `DiagnosticBundleService`, related config/log helpers).
- [x] Apply owner-only Unix file mode (`0600`) for created dump/log/diagnostic files where appropriate; keep dirs `0700`.
- [x] Add/adjust focused tests (platform-guarded) for permission behavior.
- [x] Build + Core tests pass. (Remote Linux: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug` PASS 192/0/0)

## T2 - XtermEscapeSequenceRunner stale reference (if D2=fix)

- [x] Update `tools/XtermEscapeSequenceRunner/XtermEscapeSequenceRunner.csproj` (remove missing `CsSshClient.Terminal.csproj` reference; use valid current reference).
- [x] Update `tools/XtermEscapeSequenceRunner/Program.cs` namespaces/usings for current XtermSharp.Net API.
- [x] Update fixture copy/include path to current XtermEscapeSequences fixtures.
- [x] Runner builds and executes; capture outcome (`dotnet run --project tools/XtermEscapeSequenceRunner -c Debug`). (Remote Linux: build PASS; run PASS, `coverage: 76/76 (100%) tests passed.`, 0 errors/crashes; "not implemented" fixtures counted as passed by runner design.)

## T3 - Linux rig rerun + evidence closure

- [x] Re-establish Linux rig access/tunnel (`pwshdotnet@192.168.0.12`) as needed. (SSH BatchMode OK.)
- [x] Run `bash ./tools/linux-env-diagnostics.sh`.
- [x] Run `bash ./tools/linux-smoke.sh`.
- [x] Run full Core tests on rig; collect TRX.
- [x] Run full Ssh tests on rig; collect TRX.
- [x] Run Desktop tests on rig if headless-supported; otherwise record explicit N/A. (Headless-supported; PASS.)
- [x] Run `pwsh -NoProfile -File tools/check-skipped-tests.ps1 -TrxPath <trx>` for each TRX.
- [x] If T1 landed, verify dump/log file mode is `0600` and dirs `0700` on Linux; record evidence. (Manual check: dir 700, dump/latest 600.)
- [x] Record fresh evidence in workspace `docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/evidence/` (dated file) and summarize here.
- [x] Update workspace 1206 `README.md`/`todo.md` remaining items with factual closure notes.

## T4 - Hygiene / closeout

- [x] Update `docs/changelog.md` and bump version for 0.2.12 when shipping.
- [x] Confirm `just` / `tools/dev.ps1` commands still work for touched flows. (XtermEscapeSequenceRunner build/run verified; build/test commands verified.)
- [x] Run required verification (build + Core/Ssh/Desktop tests + skip-audit; rig suite evidence recorded).
- [x] Record final verification commands/outcomes in this version docs.
- [x] Commit per `Tx` (execution discipline) and tag last commit `v0.2.12` after green verification.

## Verification record

- 2026-12-21 (Linux rig, `pwshdotnet@192.168.0.12`, Debian 6.12.111+deb13-amd64, .NET 10.0.404, CsSshClient.net `master`):
  - `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors)
  - `dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug` PASS (192 passed, 0 failed, 0 skipped)
  - `dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug` PASS (155 passed, 0 failed, 1 skipped)
  - `dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug` PASS (146 passed, 0 failed, 0 skipped)
  - `pwsh -NoProfile -File tools/check-skipped-tests.ps1 -TrxPath <trx>` PASS for core/ssh/desktop TRX (only allowlisted Windows-only `Open_PipeBusy_TimesOutCleanly` skip)
  - `bash ./tools/linux-env-diagnostics.sh` PASS
  - `bash ./tools/linux-smoke.sh` PASS (targeted Ssh 29 passed, 1 skipped)
  - `dotnet run --project tools/XtermEscapeSequenceRunner -c Debug` PASS (`coverage: 76/76 (100%) tests passed.`, no errors/crashes)
  - Manual Unix mode check: dump dir `700`, dump/latest `600` PASS.
