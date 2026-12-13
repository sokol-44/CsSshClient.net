# 0.2.5 Plan - fuzz + regression tests for recent bug surfaces

Version: CsSshClient.net 0.2.5 (test/fuzz hardening; no intended app behavior change except test seams only if required).
Current shipped version at plan time: 0.2.4 (`v0.2.4`).

## Goal

Extend/update fuzz tests and other tests, and add coverage for latest bug places (0.2.1-0.2.4 fixes/regressions) so parser/state/dispose races are guarded by automated checks.

## Scope

### A. Fuzz inventory + baseline (CsSshClient.net)
- [ ] Reconfirm enabled fuzz targets in `tools/fuzz-targets.json` (`cli`, `json`, `agent`, `sshconfig`); terminal fuzz remains in XtermSharp.Net only.
- [ ] Run short baseline campaigns (`just fuzz -Seconds 30` or `pwsh tools/dev-lib/fuzz-all.ps1 -Seconds 30`) and record PASS/FAIL/findings paths.
- [ ] Ensure `tools/.fuzz/` findings/corpus/logs remain gitignored; commit only seeds/dicts/target code.

### B. Extend/update existing fuzz targets
- [ ] `cli`: add seeds for recent CLI flags/options; keep contract "TryParse never throws / false => error / true => no error"; keep ToProfile assertions aligned with current options.
- [ ] `json`: extend seeds for hostile/edge `sessions.json`, `known_hosts.json`, export/import shapes; keep only `JsonException` as expected for load path; `SessionExportService.Import` must not throw.
- [ ] `agent`: extend seeds for malformed/truncated/oversized framed replies and sign/list paths; keep only `SshAgentException` expected.
- [ ] `sshconfig`: extend seeds (CRLF, comments, quoted/escaped values, hostile patterns, long lines) and confirm no-throw contract.

### C. New fuzz targets for parser bug surfaces
- [ ] Add `forwardspec` target: `ForwardSpec.TryParse` / parse path must not throw on hostile UTF-8/NUL-split input; valid parses exercised (roundtrip/invariants) without asserting UI-only behavior.
- [ ] Add `proxyjump` target: `ProxyJumpSpec.TryParse` / parse path must not throw on hostile input; valid parses exercised.
- [ ] Consider `knownhosts`/host-key-line target only if a pure parse seam exists (no real file IO, no network). If not pure, add property/unit tests instead of libFuzzer target.
- [ ] Register new targets in `tools/CsSshClient.Fuzz/Program.cs`, `tools/fuzz-targets.json`, and add seed dirs under `tools/fuzz-seeds/`.

### D. Fuzz regression coverage
- [ ] If any campaign produces findings, minimize/repro and fix root cause (parser/validation only; no behavior expansion).
- [ ] Add deterministic regression tests for fixed findings (unit tests) named by target/input shape; do not depend on gitignored `tools/.fuzz/findings/`.
- [ ] Update `tools/fuzz.dict` / seeds with minimized corpus inputs worth keeping.

### E. Other tests - latest bug places (0.2.1-0.2.3)

#### E1. SshNetSession (viewport/dispose/teardown)
- [ ] Extend `SshNetSessionViewportTests` for: resize after dispose is ignored/no throw; replay not produced after dispose; late viewport wait cancel/timeout behavior remains safe.
- [ ] Add focused teardown tests where seams allow: no double-disconnect path; dispose order contract (SshClient before ShellStream) guarded by a small test seam/fake if feasible; timeout/cancel during dispose does not throw.
- [ ] Keep real SSH.NET socket tests out of unit tests; use existing internal hooks/fakes.

#### E2. Desktop shutdown/dispose deadlock regression
- [ ] Add `MainWindowViewModel`/`TerminalViewModel` tests for disposal/shutdown completing when a dependency blocks briefly (fake slow `IAsyncDisposable`/`IDisposable`) - regression guard for "await dispose on UI context" deadlock pattern.
- [ ] Assert `ConfigureAwait(false)`-sensitive paths by behavior (task completes under synchronous context) where practical; keep VSTHRD analyzer enabled.
- [ ] `App` exit-path smoke is manual (Avalonia lifetime) unless a safe headless seam exists.

#### E3. Diagnostics/logging bug-surface checks
- [ ] `DebugLog`: ring overflow keeps latest lines, level filtering, UTC timestamp format `yyyy-MM-dd_HH:mm:ss`, concurrent append/read does not throw.
- [ ] `SessionDiagnosticsRegistry`: add/remove/snapshot concurrency smoke; snapshot is stable for dump/report.
- [ ] `CrashReportBuilder` / `DiagnosticBundleService` / `SessionExportService`: malformed/hostile input paths return controlled errors, never throw unexpected exceptions.

#### E4. Parser/security surfaces
- [ ] `ForwardSpecParser`/`ForwardSpec`: valid/invalid/hostile cases, roundtrip invariants, no throw.
- [ ] `ProxyJumpSpec`: valid/invalid/hostile cases, roundtrip invariants, no throw.
- [ ] `KnownHostsVerifier` / host-key parsing helpers: malformed lines, host pattern edge cases, hashed-host markers, no throw / controlled reject.
- [ ] `HostKeyDecisionHelper.Apply`: trust/reject/mismatch decisions and no mutation on reject paths.

### F. Verification / release
- [ ] `dotnet build CsSshClient.slnx -c Debug` clean.
- [ ] Targeted tests (new/affected) pass; then full relevant suites (`CsSshClient.Core.Tests`, `CsSshClient.Ssh.Tests`, `CsSshClient.Desktop.Tests`) as budget allows.
- [ ] Fuzz baseline/follow-up campaign results recorded in `0.2.5/fuzz-report.md` (or `todo.md` notes) with exact commands and findings disposition.
- [ ] Bump version/changelog/tag to 0.2.5 when shipped.

## Constraints / risks
- Do not add real-network/real-agent fuzz tests; use in-memory seams.
- Do not commit `tools/.fuzz/` corpora/findings/logs.
- Terminal parser fuzz belongs to XtermSharp.Net, not CsSshClient.net.
- Avoid broad refactors for testability; prefer small internal seams/fakes consistent with existing tests.
- Keep SSH.NET dispose behavior aligned with 0.2.1 fix (SshClient before ShellStream, timeout, no double disconnect).
