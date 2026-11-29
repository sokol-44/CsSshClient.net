# 0.1.24 Plan - close open fuzz crash crash-97a76894 (Backspace X=-1) + reconcile 0.1.18 release state

Source spec: follow-up to 0.1.18 double-check (AGENTS.md line 16). Single open fuzz artifact
crash-97a76894 (terminal) still crashes with "terminal invariant violated: X=-1" and is not
covered by any FuzzCrashRegressionTests. Root cause: Backspace left-of-margin compensating
decrement drives X below 0. Secondary: stale tag v0.1.18, stale docs, gitignored fuzz-findings.

## Findings
- crash-97a76894: REPRO-CRASH (X=-1) via tools/fuzz-repro.ps1; not referenced in tests.
- Terminal.Backspace else-branch `if (buffer.X < left) buffer.X--;` (and adjacent) can push X below 0;
  RestrictCursor at entry does not protect post-decrement.
- Tag v0.1.18 -> a136b48 (T3); fixes T5-T9 at cb5475d..2dd9332 not included. todo T4 retag marked [x] but never executed.
- Docs stale: "full suite green (635). Re-fuzz re-run in progress." (actual 640 + open crash).
- tools/fuzz-findings/ entirely gitignored (0 tracked); tests depend on local files.

## Tasks
- T1 Root-cause confirmation + synthetic test (red).
- T2 Vendor guard in Backspace + audit other X-- sites (green).
- T3 Verification: full suite 641, fuzz-repro REPRO-CLEAN, fresh campaign clean.
- T4 Docs update (AGENTS, changelog, 0.1.18 todo, terminal-compat).
- T5 Tag decision (recommended: do not force-move; document).
- T6 (optional) fuzz-findings hygiene.

Terse machine-to-machine output only.