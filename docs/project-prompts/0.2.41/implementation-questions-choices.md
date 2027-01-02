# 0.2.41 Implementation Questions / Choices

## 1. Scope of the 3829 external Roslyn INFO findings

- Context: SonarCloud reports 3850 issues: 21 non-INFO (2 BLOCKER, 15 MAJOR, 4 MINOR vulnerability) and 3829 INFO imported from existing Roslyn analyzers. Most INFO are style/formatting (`MA0211` 1270, `VSTHRD111` 395, `MA0219` 213, etc.), but some flag real risk (`CA2012`, `CA1001`, `VSTHRD002`, `VSTHRD100`, `MA0009`, `VSTHRD103`, `MA0011`, `MA0224`/`MA0225`).
- Options:
  - [x] Fix all 21 non-INFO issues + the targeted high-signal external rule subset listed in `plan.md`; keep bulk style INFO as documented baseline.
  - [ ] Fix all 3850 issues in one version.
  - [ ] Fix only the 21 non-INFO issues and ignore all external INFO.
- Comment/Reason: Fixing 3829 style diagnostics is a large low-value churn and risks unrelated regressions; fixing only non-INFO leaves real reliability/security findings (dropped ValueTask, sync-over-async, async void, regex DoS) open. The selected split removes all actionable defects while keeping the version reviewable; bulk INFO can be handled by a separate analyzer-baseline decision if desired.

## 2. CancellationToken policy for `S8949` / `MA0040`

- Context: Sonar marks 10 call sites (`SshNetSession.cs`, `TerminalViewModel.cs`, `DumpAndExitService.cs`, `FileTransferService.cs`) for not passing a cancellation token; some are teardown/lock waits where passing an already-cancelled token would abort cleanup.
- Options:
  - [x] Pass the owning token where cancellation is intended; use explicit `CancellationToken.None` with an explanatory comment where cleanup must finish despite cancellation; preserve existing timeout bounds.
  - [ ] Pass the suggested token at every site blindly.
  - [ ] Suppress `S8949`/`MA0040` globally.
- Comment/Reason: Example: `FileTransferService.DisposeAsync` cancels `_lifetime` before awaiting `_gate.WaitAsync`; passing `_lifetime.Token` there would throw instead of cleaning up handles. Explicit `CancellationToken.None` documents intent and satisfies the rule while keeping safe teardown; connect/reconnect waits use the owning `_reconnectCts.Token` so shutdown cancels them as intended.

## 3. Regex hardening approach (`S6444` / `MA0009` / `SYSLIB1045`)

- Context: Four static regex instances in `DumpAndExitService` and `DiagnosticBundleService` are flagged for missing timeout (vulnerability) and ReDoS risk, and for not using source generation.
- Options:
  - [x] Convert to `[GeneratedRegex(..., matchTimeoutMilliseconds)]` on partial classes with a bounded timeout (e.g. 250-1000 ms) and keep behavior identical.
  - [ ] Add only runtime `Regex` constructor timeouts.
  - [ ] Use `RegexOptions.NonBacktracking`.
  - [ ] Suppress `S6444`/`MA0009`.
- Comment/Reason: `GeneratedRegex` satisfies `SYSLIB1045`, supports a timeout for `S6444`/`MA0009`, and avoids runtime compilation; the patterns are mostly linear simple redaction patterns and existing behavior/tests must remain unchanged. NonBacktracking is unnecessary and could alter supported regex features/behavior.

## 4. `CA1001` disposable ownership decisions

- Context: Three types own disposable fields but are not disposable: `SshJumpForward._port` (`ForwardedPortLocal`), `BlobWriter._buffer` (`MemoryStream`), `TerminalViewModel._reconnectCts`.
- Options:
  - [x] Make ownership explicit: handle SSH forward lifetime correctly (implement disposal or explicit non-owning pattern matching SSH.NET behavior), replace `BlobWriter`'s `MemoryStream` with a non-disposable buffer writer (e.g. `ArrayBufferWriter<byte>`) or dispose it deterministically, and dispose/clear `_reconnectCts` in `TerminalViewModel.DisposeAsync` and reconnect lifecycle.
  - [ ] Suppress `CA1001` for all three types.
  - [ ] Add `IDisposable` everywhere even if ownership is external.
- Comment/Reason: Fixing ownership prevents leaks and double-disposal; `BlobWriter` is a short-lived per-call helper where using `ArrayBufferWriter<byte>` removes questionable ownership without changing API. `_reconnectCts` is created per reconnect cycle and must be disposed on cycle end and tab disposal. `SshJumpForward`'s forward is registered with `SshClient`, so disposal must follow SSH.NET's client-owned lifecycle to avoid double-dispose.

## 5. `VSTHRD002` sync-wait handling

- Context: 12 synchronous waits on tasks exist in production SSH/auth/prompt paths and one test; some are behind interfaces/callbacks that may be synchronous for compatibility.
- Options:
  - [x] Remove sync waits where APIs can become async without breaking callers; for remaining sync-contract sites, use a safe mechanism (`JoinableTaskFactory`/`Task.Run`-free runtime pattern or justified local suppression with a comment) and verify no UI-thread deadlock.
  - [ ] Convert all public APIs to async (large surface change).
  - [ ] Leave as-is with global suppression.
- Comment/Reason: Making all APIs async would exceed scope and risk breaking SSH.NET callbacks/tests. The selected approach fixes real deadlock risk while respecting callback contracts; each remaining suppression must document why sync waiting is required and why it cannot deadlock.

## 6. `MA0224` / `MA0225` JSON options

- Context: Four `JsonSerializerOptions` instances do not set `RespectNullableAnnotations` / `RespectRequiredConstructorParameters`.
- Options:
  - [x] Verify existing persisted JSON round-trip tests, enable both flags on each options instance, fix any failing serialization metadata; if a legacy-compatibility site intentionally allows older JSON, document/suppress that site with a comment.
  - [ ] Enable flags everywhere without tests.
  - [ ] Suppress the rules.
- Comment/Reason: These flags tighten nullability/required-member enforcement and can alter persisted-file compatibility; round-trip tests are mandatory before enabling. Per-site evaluation avoids breaking existing user configs/sessions.

## 7. Version bump and release

- Context: Current version is `0.2.40`; fixes are behavior/correctness changes requiring a new patch version.
- Options:
  - [x] Bump to `0.2.41`, update changelog/AGENTS, verify, and tag `v0.2.41` on final task commit.
  - [ ] Fold fixes into `0.2.40` (rewrite tag).
- Comment/Reason: `v0.2.40` is already released/tagged and documented; a new patch version preserves release history and follows the commit/tag discipline.
