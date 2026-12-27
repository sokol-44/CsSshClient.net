# 0.2.32 - Plan - SshNetSession.ConnectAsync decomposition (CS-03)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice CS-03.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Behavior-preserving decomposition of `SshNetSession.ConnectAsync` (142 NLOC, CCN 24). High-risk lifecycle code: preserve ordering, cancellation, timeouts, auth, forwarding, and diagnostics.

## Phases

- T1: baseline + before metrics + review tests/gaps.
- T2: extract small helpers from ConnectAsync (minimal, behavior-preserving).
- T3: full verification + bump/changelog/docs + tag v0.2.32.

## Outcome

- Completed (2026-12-27, CS-03 only). Extracted `OpenShellAndStartReadLoopAsync` from `ConnectAsync` (behavior-preserving). ConnectAsync reduced from 142 NLOC/CCN 24 to 91 NLOC/CCN 15. Build/tests/format/dev.ps1 check PASS.

