# 0.2.12 plan - Linux test parity / cross-platform reliability closure (1206)

## Source / scope

- Source work item: `../../../../docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (1206, "Linux test parity & cross-platform reliability").
- Scope rule (required): **this project item (1206) is the only scope of this version.** No unrelated fixes/features.
- Prior implementation context: `../0.2.7-linux-test-parity-cross-platform-reliability-1206.md` and `../0.2.7/` (bulk of 1206 delivered there).

## Overview

1206 is mostly implemented (qA-E answered, OS matrix/skip policy, Linux smoke/diagnostics, ssh-keygen parity, SSH.NET cancel/connect hardening, Linux rig evidence). This version closes the remaining gaps named by the 1206 README/todo:

1. Full filtered Linux rig suite rerun + fresh recorded evidence (previous rerun blocked by tunnel).
2. Linux dump/log file mode `0600` follow-up (Q6 evidence showed dirs `0700`, dump files `664`).
3. Stale `tools/XtermEscapeSequenceRunner` reference (tool still points to removed `CsSshClient.Terminal.csproj` / old namespace / old fixture path).

## Decisions (confirm before coding)

- **D1 - 0600 hardening:** include dump/log file-mode hardening in 1206 closure? (Recommended: yes; small, closes explicit README gap.)
- **D2 - XtermEscapeSequenceRunner:** fix stale tool reference in 1206 closure, or de-scope with explicit rationale? (Recommended: fix in-place; closes explicit README gap.)
- **D3 - "Full filtered Linux rig suite" definition:** use 0.2.7 baseline = `bash ./tools/linux-env-diagnostics.sh` + `bash ./tools/linux-smoke.sh` + full `CsSshClient.Core.Tests` + full `CsSshClient.Ssh.Tests` (and Desktop tests when headless-supported on rig) + `tools/check-skipped-tests.ps1` over produced TRX files; record pass/fail/skip counts and artifact paths. (Recommended: yes.)

See `implementation-questions-choices.md`.

## Architecture / risk notes

- **File permissions (D1):** `DumpAndExitService.WriteDump()` currently creates dump files that were observed as `664` on Linux (Q6 evidence). `DiagnosticsConfigLoader` already applies `DiagnosticsFileSecurity.TryRestrictToOwner` for dirs (`0700`). Fix should apply owner-only file mode on Unix for dump/log files created by diagnostics paths (DumpAndExitService / DebugLog / DiagnosticBundleService as applicable), without changing Windows behavior or logging secrets.
- **XtermEscapeSequenceRunner (D2):** current stale state (`tools/XtermEscapeSequenceRunner/XtermEscapeSequenceRunner.csproj`) references removed `..\..\src\CsSshClient.Terminal\CsSshClient.Terminal.csproj`; `Program.cs` uses `CsSshClient.Terminal.Bridge` and `XtermSharp`. Terminal engine/bridge now live in sibling `XtermSharp.Net` repo (`XtermSharp.Net.Avalonia` bridge: `XtermSharp.Net.Avalonia.Bridge.TerminalBridge`; engine namespace `XtermSharp.Net`). Fixtures moved to XtermSharp.Net tests. Fix must be minimal and not modify terminal engine behavior; prefer stable reference strategy consistent with repo (decision).
- **Rig evidence (T3):** main blocker is tunnel/rig availability. Do not mark 1206 done without recorded rerun evidence or an explicit user-approved deferral.
- **Skip governance:** do not add untracked skips. Any skip must pass `tools/check-skipped-tests.ps1` allowlist policy.

## Phased tasks / checkpoints

### T0 - Scope/decision lock (docs)
- Create/confirm this version structure (`plan.md`, `todo.md`, `implementation-questions-choices.md`, top-level spec).
- Confirm D1/D2/D3 decisions before code changes.

### T1 - Dump/log file mode 0600 hardening (if D1=yes)
- Locate all diagnostic file-creation paths (minimum: `src/CsSshClient.Core/Services/DumpAndExitService.cs`; also check `DebugLog` / `DiagnosticBundleService` / loader).
- Apply owner-only file permissions on Unix for newly created sensitive diagnostic files; keep dir `0700` behavior.
- Add focused platform-guarded test(s) where feasible.

### T2 - XtermEscapeSequenceRunner stale reference fix (if D2=fix)
- Update `tools/XtermEscapeSequenceRunner/XtermEscapeSequenceRunner.csproj` to valid project/package reference(s).
- Update `tools/XtermEscapeSequenceRunner/Program.cs` namespaces/usings to current XtermSharp.Net API.
- Update fixture copy/include path to current fixture location.
- Confirm runner builds and runs; record outcome (pass/error/not-implemented coverage) in version docs.

### T3 - Linux rig rerun + evidence closure
- Run agreed filtered suite on Debian rig (`pwshdotnet@192.168.0.12`) via tunnel.
- Collect TRX outputs and run skip-audit.
- If T1 landed, verify dump/log file mode `0600` / dir `0700` on Linux.
- Record evidence (new dated file in workspace work item `evidence/` and summary here). No secrets.

### T4 - Hygiene / closeout
- Update changelog + version to 0.2.12 when shipping.
- Ensure `just` / `tools/dev.ps1` commands still work.
- Run full required verification; record final outcomes.
- Tag last commit `v0.2.12` after green verification (execution discipline).
- Update workspace 1206 `README.md`/`todo.md` to closed/remaining-notes state.

## Verification commands

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug
dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug
dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj -c Debug
pwsh -NoProfile -File tools/check-skipped-tests.ps1 -TrxPath <trx>
dotnet run --project tools/XtermEscapeSequenceRunner -c Debug   # if D2=fix
```

Linux rig (opt-in but required for 1206 closure):

```bash
bash ./tools/linux-env-diagnostics.sh
bash ./tools/linux-smoke.sh
dotnet test tests/CsSshClient.Core.Tests/CsSshClient.Core.Tests.csproj -c Debug
dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug
```

## Dependencies / handoff

- Depends on existing 0.2.7 1206 implementation and Linux rig access.
- Workspace work-item evidence lives in `docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/`.
- XtermSharp.Net code changes are out of scope; only a reference to sibling repo may be considered for D2 if explicitly chosen.

## Outcome / source refs

- Outcome: pending (structure created).
- Sources: 1206 README/plan/todo/evidence; 0.2.7 spec/plan/todo/answers; `docs/development/os-test-matrix.md`; `tools/linux-smoke.sh`; `tools/check-skipped-tests.ps1`.
