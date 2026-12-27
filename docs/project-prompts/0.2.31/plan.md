# 0.2.31 - Plan - Core spec/config parser cleanup (CS-02)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-02.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Behavior-preserving cleanup of `ForwardSpecParser`, `ProxyJumpSpecParser`, `SshConfigParser`.

## Phases

- T1: baseline + before metrics + confirm tests.
- T2: refactor ForwardSpecParser/ProxyJumpSpecParser.
- T3: refactor SshConfigParser (add characterization tests if needed).
- T4: full verification + version bump/changelog/tag.

## Outcome

- Completed (2026-12-27, CS-02 only). Core parser decomposition done with preserved behavior; build/tests/format/dev.ps1 check PASS; lizard target hotspots cleared.

