# 0.2.12 implementation questions / choices - 1206 closure

Source work item: `../../../../docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (1206).
Scope rule: this project item (1206) is the only scope of this version (no unrelated fixes/features).

## D1 - Linux dump/log file mode 0600 hardening

**Question:** Include the Linux dump/log file mode `0600` follow-up in this 1206 closure version?

**Context:** 1206 README lists "Linux dump/log file mode 0600 follow-up" as remaining. Q6 evidence (`docs/projects/20261213-1206-linux-test-parity-and-cross-platform-reliability/evidence/linux-rig-q6-2026-12-15.md`) found dump dirs `0700` PASS but dump files `664` (`rw-rw-r--`) created by `DumpAndExitService.WriteDump()`. 0.2.7 todo noted "file 0600 not requested by user after observed 664 - not fixed".

**Options:**

- [x] **D1-A (Recommended):** Include in 0.2.12. Apply owner-only Unix file mode (`0600`) to created dump/log/diagnostic files where appropriate; keep dirs `0700`; add focused test; verify on Linux rig.
  - Impact: closes explicit 1206 README gap; small security hardening; low regression risk if scoped to diagnostic file creation.
- [ ] **D1-B:** De-scope from 1206 closure. Leave explicit note in 1206 README/todo that 0600 was observed but intentionally not changed.
  - Impact: no code risk now; leaves a known permission-hardening gap open.

**Selected:** D1-A

Comment/Reason:
- Confirmed by user (2026-12-21). Include 0600 hardening to close 1206 README gap.

## D2 - Stale XtermEscapeSequenceRunner tool reference

**Question:** How should 0.2.12 handle the stale `tools/XtermEscapeSequenceRunner` reference listed as remaining by 1206?

**Context:** `tools/XtermEscapeSequenceRunner/XtermEscapeSequenceRunner.csproj` references removed `..\..\src\CsSshClient.Terminal\CsSshClient.Terminal.csproj` (terminal extracted in 0.2.0). `Program.cs` uses `CsSshClient.Terminal.Bridge.TerminalBridge` and `XtermSharp.TerminalOptions`; fixture copy path points to removed `tests/CsSshClient.Terminal.Tests/XtermEscapeSequences/**`. Terminal bridge now lives in sibling `XtermSharp.Net` (`src/XtermSharp.Net.Avalonia/Bridge/TerminalBridge.cs`, namespace `XtermSharp.Net.Avalonia.Bridge`; engine namespace `XtermSharp.Net`). XtermSharp.Net also has xUnit conformance tests (`tests/XtermSharp.Net.Tests/Conformance/XtermEscapeSequenceTests.cs`). 0.2.7 marked this blocked/separate follow-up; 1206 README still lists it as remaining.

**Options:**

- [x] **D2-A (Recommended):** Fix in-place in CsSshClient.net. Repoint csproj to valid reference(s), update namespaces/usings, update fixture path, and make `dotnet run --project tools/XtermEscapeSequenceRunner -c Debug` build/run again. Keep scope to the runner only.
  - Impact: closes explicit 1206 README gap; restores conformance runner command; may require choosing stable reference strategy (sibling project ref vs package ref) consistent with workspace/repo.
- [ ] **D2-B:** Move/replace runner responsibility to XtermSharp.Net and update CsSshClient.net `dev.ps1`/docs to point there.
  - Impact: cleaner ownership but crosses repos and broadens scope/risk.
- [ ] **D2-C:** De-scope from 1206. Record explicit rationale in 1206 and keep as separate follow-up.
  - Impact: no code change; 1206 cannot claim this remaining item closed.

**Selected:** D2-A

Comment/Reason:
- Confirmed by user (2026-12-21). Fix in-place in CsSshClient.net (runner only, no engine changes).

## D3 - "Full filtered Linux rig suite" evidence bar

**Question:** What counts as the "full filtered Linux rig suite" rerun required to close 1206?

**Context:** 1206 todo says "Re-run full filtered Linux rig suite and record evidence (blocked this pass: remote tunnel not re-established)". 0.2.7 already recorded a 2026-12-16 Linux rig smoke + full Core/Ssh run with skip-audit. The closure rerun needs an unambiguous definition.

**Options:**

- [x] **D3-A (Recommended):** Use 0.2.7 baseline as minimum closure bar: `bash ./tools/linux-env-diagnostics.sh` + `bash ./tools/linux-smoke.sh` + full `CsSshClient.Core.Tests` + full `CsSshClient.Ssh.Tests` on rig; Desktop tests on rig when headless-supported (otherwise explicit N/A); collect TRX for each test run and pass `tools/check-skipped-tests.ps1` for each TRX; record commands/results/skip counts/artifact paths in dated evidence file.
  - Impact: matches existing 1206 tooling/matrix; gives fresh evidence; clear pass/fail bar.
- [ ] **D3-B:** Require broader rig coverage (including publish/ldd/manual Desktop GUI smoke) as mandatory.
  - Impact: stronger confidence but adds manual/operator dependencies; may block closure.

**Selected:** D3-A

Comment/Reason:
- Confirmed by user (2026-12-21). Use 0.2.7 baseline (diagnostics + smoke + full Core/Ssh + Desktop if headless-supported + TRX skip-audit).

## D4 - Version number confirmation

**Question:** Use `0.2.12` for this closure pass?

**Context:** CsSshClient.net `Directory.Build.props` is currently `0.2.11`; latest prompt folder is `0.2.11`. 0.2.12 does not exist.

**Options:**

- [x] **D4-A (Recommended):** Use `0.2.12` (next patch) for the 1206 closure version.
  - Impact: follows existing sequential patch versioning.
- [ ] **D4-B:** Use a different version number chosen by maintainer.
  - Impact: requires renaming prompt files/folder before execution.

**Selected:** D4-A

Comment/Reason:
- Confirmed by user (2026-12-21). Use 0.2.12 (next patch).