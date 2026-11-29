# 07 — Versioning & Spec Directory Schema

## Semantic Versioning

C#sshClient.net follows [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html):
`MAJOR.MINOR.PATCH`, no build metadata in released versions.

| Component | Bump when… | Examples |
| --- | --- | --- |
| MAJOR | Incompatible change to persisted data (`sessions.json`, `known_hosts.json` schema), Core public contracts (`ISshSession`, `ITerminalBridge`, `ISessionStorage`), or user-visible config/CLI behavior | storage schema migration that old builds cannot read; breaking interface change |
| MINOR | Backwards-compatible functionality added | new auth method, new terminal feature (e.g. DECRCRA), new UI capability |
| PATCH | Backwards-compatible bug fixes | rendering artifact fix, vendor-engine correction, transport race fix |

Pre-1.0 rule: while the version is `0.y.z` the public surface is unstable;
breaking changes bump MINOR (`0.2.0`), fixes bump PATCH (`0.1.1`).
`1.0.0` is declared when the acceptance criteria in `06-testing-and-verification.md`
pass against a release build with no known client-side gaps.

## Single source of truth

- `<Version>` in `Directory.Build.props` — propagates to every assembly
  (`AssemblyVersion`, `FileVersion`, `InformationalVersion`).
- Bump it in the same commit that introduces the change requiring the bump.
- Tag releases `v<Version>` (e.g. `v0.1.0`).

## Versioned spec directories (`docs/prompt/<version>/`)

The specification set that produced a version lives in `docs/prompt/<version>/`:

```text
docs/prompt/
  0.1.0/          ← specs for the 0.1.0 development line (milestones 1–5)
    00-architecture-and-boundaries.md
    01-core-contracts.md
    02-ssh-and-ppk-spec.md
    03-terminal-and-skia-rendering.md
    04-avalonia-ui-and-mvvm.md
    05-implementation-roadmap.md
    06-testing-and-verification.md
    07-versioning-and-spec-schema.md   (this file)
```

Rules:
- A spec directory is **frozen at release**: after tagging `vX.Y.Z`, do not edit
  `docs/prompt/X.Y.Z/` except for factual errata (annotate, don't rewrite).
- **Erratum 2026-11-22 (user directive): PATCH versions do NOT copy the spec
  set.** A `docs/prompt/<patch-version>/` directory contains only `plan.md` +
  `todo.md`, which **link** to the governing base specs (e.g. 0.1.1 → 0.1.0).
  Only MINOR/MAJOR work (spec changes) copies the latest set to
  `docs/prompt/<new-version>/` and amends it there; update `<Version>` and all
  spec references (`AGENTS.md`, `.opencode/instructions/`, README, XML doc
  comments) in the same commit.
- Code comments reference specs as `docs/prompt/<version>/NN-…` so the trail from any
  source line to its governing spec stays resolvable after later versions ship.

## Current version

**0.1.1** (PATCH, in progress) — test-coverage expansion; plan/tasks in
`docs/prompt/0.1.1/plan.md` + `todo.md`, specs remain this 0.1.0 set.
0.1.0 baseline: all five milestones complete (Gates 1–5); RigProbe 16/16 live PASS.