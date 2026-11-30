# UI & Desktop — Gap Register

Spec source: `docs/project-prompts/0.1.36-add-ui-interface-changes.md`

## Deferred / non-goals (0.1.36)
- Consolas, Courier New: proprietary Microsoft fonts; not bundled. "System default" resolves them when installed. No named combo entry.
- Structured negotiated cipher/KEX/compression and live forwarded bound ports: not exposed on `ISshSession`; `ForwardingManager` is internal and reports only via diagnostics. Needs a new Core/Ssh `IConnectionInfoSnapshot` contract in a separate increment; do NOT parse log lines.
- Font shaping / ligatures / weight variants: baseline `SKFont` only.
- Short alias for `--no-tabs`: user requires long-only.
- Theme redesign, docking, multi-pane: architecture scope exclusion.

## Environment note (0.1.36 T1)
- `dotnet test CsSshClient.slnx --no-build` reports 12 pre-existing failures in `FuzzCrashRegressionTests`: all replay artifacts under `tools/fuzz-findings/terminal/` are gitignored (`.gitignore:490`) and absent from this checkout. Unrelated to T1 changes. Focused Core (148/148) and Desktop (95/95) suites pass; restore/generate the artifact files before using the full-suite count as a gate.
- Local tags stop at `v0.1.29` despite `docs/changelog.md` claiming `v0.1.35 -> 36dd837`; verify before relying on tag-derived metadata. `v0.1.36` is created at the final T6 commit; earlier claimed tags need separate backfill.
- Full-suite headless Avalonia tests are flaky when assemblies run in parallel: one `DiagnosticsViewModelTests.Clear_EmptiesBufferAndPending` cleanup failure (`Dispatcher` thread affinity) seen once on 2026-11-30, clean on immediate re-run (757/757 excluding the 12 missing fuzz artifacts). Not introduced by 0.1.36.
