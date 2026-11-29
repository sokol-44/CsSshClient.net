# 0.1.19 Plan - profiling toolchain

Source spec: `docs/project-prompts/0.1.19-add-profiling-toolchain.md`. Scope: dev tooling/investigation only; no product code or test-gate changes.

## Overview
Prove four local profiling paths (dotnet-trace/counters, PerfView, SpeedScope, gcdump/dump) on this host against a headless terminal feed workload; turn RigProbe-style stress into CPU/heap/lock evidence; record findings, never silently fix them here.

## Architecture decisions
- Artifacts in gitignored `tools/.profile/` with dated names; reports in `docs/prompt/0.1.19/`.
- `tools/profile.ps1` wraps all capture paths; `dotnet-dump` documented local-only (pauses target).
- Host inventory first (PerfView 4.0.2, Just 1.59.0, speedscope 1.25.0, dotnet-gcdump/dump/trace/counters 10.0.750501 already installed) -> no reinstalls (no duplicated work).
- Global dotnet tools not on PATH in this shell -> script resolves `%USERPROFILE%\.dotnet\tools`.
- Headless workload = RigProbe/fuzz feed path (same TerminalBridge/XtermEngine code, no GUI automation); GUI Desktop capture documented in script comments.
- 0.1.13 baseline numbers were deferred; this increment establishes first measured numbers vs the Milestone 5 contract (≤4 ms parse / ≤30 ms lock wait).

## Task list
- T1 Toolchain inventory + `tools/profile.ps1` capture wrapper.
- T2 Capture evidence: trace/counters/gcdump/dump on live workload; save artifacts + command log.
- T3 Analysis: PerfView CPU/GC view + SpeedScope flamegraph; findings register.
- T4 Docs (usage/references/README/AGENTS/memories) + build/test/rig gates.

## Checkpoints
- After T2: all four capture types exist and are readable.
- After T4: Debug build + full unit suite + rig green; docs current.

## Risks
| Risk | Mitigation |
|---|---|
| PerfView MSIX path not on PATH | Use GitHub release single-file `PerfView.exe` in `tools/.profile/` (gitignored). |
| `dotnet-dump` pauses target | Local stress only; never in gates. |
| Stale/mis-triaged captures | Dated dirs; reports cite exact commands + artifacts from that run only. |

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
