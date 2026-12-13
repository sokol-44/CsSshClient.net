# 0.2.5 TODO - fuzz + regression tests for recent bug surfaces

Source: `plan.md` (this folder). Current shipped version at plan time: 0.2.4.

## A. Fuzz inventory + baseline
- [x] Confirmed enabled targets (`cli`, `json`, `agent`, `sshconfig`); terminal fuzz not in CsSshClient.net.
- [ ] Run baseline short campaigns (30s each) and record results/findings paths.
- [x] Confirmed `tools/.fuzz/` outputs are gitignored (no fuzz outputs committed).

## B. Extend/update existing fuzz targets
- [ ] `cli`: add/refresh seeds for current options; keep TryParse/ToProfile contract assertions current.
- [ ] `json`: add hostile sessions/known_hosts/export-import seeds; preserve JsonException-only contract for loads.
- [ ] `agent`: add malformed framed reply seeds for list/sign paths; preserve SshAgentException-only contract.
- [ ] `sshconfig`: add hostile config seeds (CRLF/comments/escapes/long lines); preserve no-throw contract.

## C. New fuzz targets
- [x] Add `forwardspec` fuzz target + seeds + registry/program wiring.
- [x] Add `proxyjump` fuzz target + seeds + registry/program wiring.
- [ ] (deferred) Evaluate `knownhosts` pure-parse target; if no pure seam, cover with unit/property tests instead.

## D. Fuzz regressions
- [ ] Repro/minimize any findings; fix root cause.
- [ ] Add deterministic regression tests for fixed findings.
- [ ] Update seeds/dict with valuable minimized inputs.

## E. Latest bug-place tests
- [ ] `SshNetSession`: extend viewport/dispose/timeout/no-throw coverage (test-seam/fake only, no real sockets).
- [ ] `MainWindowViewModel`/`TerminalViewModel`: disposal/shutdown completion regression tests (slow fake disposable; no UI-context deadlock behavior).
- [x] `DebugLog`: existing ring/level/concurrency tests; fixed tail tests to match timestamped ring format.
- [x] `SessionDiagnosticsRegistry`: add/update/unregister/redaction + concurrency smoke tests.
- [x] `CrashReport`: capture/aggregate exception context tests (Core).
- [ ] `ForwardSpec`/`ProxyJumpSpec`: hostile parse + roundtrip invariants.
- [ ] `KnownHostsVerifier`/host-key parse helpers: malformed/edge cases + controlled reject.
- [ ] `HostKeyDecisionHelper.Apply`: decision/mutation regression cases.

## F. Verification / release
- [x] Build Debug clean.
- [x] Run targeted/new tests and relevant suites (Core 183, Ssh 152, Desktop 135 passed).
- [ ] Record fuzz commands/results (and any findings disposition).
- [x] Bump version/changelog/tag to 0.2.5.
