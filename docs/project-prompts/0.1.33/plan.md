# Implementation Plan: SSH.NET Client Feature Parity — Algorithm Surface + Multi-Identity

Source spec: `docs/project-prompts/0.1.33-add-sshnet-client-feature-parity.md`

## Overview

First free patch increment after 0.1.32 (dev-tooling stash removal). Adds an
ordered algorithm preference surface for KEX/MAC/host key alongside existing
`Ciphers`, and makes repeated `-i` accumulate into an ordered identity list
instead of last-wins. No new NuGet dependencies; no change to negotiation
defaults when option lists are empty.

## Architecture Decisions

- Core stays BCL-only: parser validates list *syntax*; the Ssh layer validates
  names against `ConnectionInfo` dictionaries before mutation (same seam as
  `ApplyCipherPreference`). Unknown names fail before TCP connect → exit 2.
- Preference lists are `IReadOnlyList<string>` on `SessionProfile`; JSON
  persistence is automatic (System.Text.Json serializes the record) and legacy
  files load with empty lists.
- `IOrderedDictionary<string,T>` reorders in place: validate every list first,
  then clear/commit all three so a bad list never partially mutates state.
- Negotiated values are read from `client.ConnectionInfo` (nullable strings:
  `CurrentKeyExchangeAlgorithm`, `CurrentHostKeyAlgorithm`,
  `CurrentClientEncryption`, `CurrentServerEncryption`,
  `CurrentClientHmacAlgorithm`, `CurrentServerHmacAlgorithm`) and emitted at
  diagnostic level 2 only.
- Agent-first auth order and `IdentitiesOnly=yes` semantics are unchanged;
  accumulated `-i` paths map to the existing `SessionProfile.IdentityFiles`.

## Task List

### Foundation
- [x] T1: algorithm preference lists (Core model/CLI, Ssh reorder + diagnostics, Desktop VM wiring)

### Checkpoint: Foundation
- [x] Build 0 warnings; full test suite green (661/661); parser fail-fast matrix verified

### Features
- [x] T2: ordered multi-identity CLI (`-i` accumulates, maps to `IdentityFiles`)

### Checkpoint: Features
- [x] Build + tests green (670/670); identity order preserved in profile

### Polish
- [ ] T3: docs/gap register sync + final verification

### Checkpoint: Complete
- [x] Spec §6 acceptance criteria met (rig manual-only, not a gate); one commit per task; `git diff --check` clean

## Risks and Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Unknown algorithm name silently falls back to default order | High (security) | Validate all names against `ConnectionInfo` keys before `Clear()`; throw `ArgumentException` → CLI exit 2 |
| PQC names may not exist in rig OpenSSH build | Low | Do not add defaults; expose only when explicitly requested |
| Diagnostics leak secrets | High | Emit algorithm names only; no keys/passphrases at any level |
| Legacy `sessions.json` without new fields | Low | Record defaults (`[]`) deserialize to empty lists |

## Open Questions

- None (user approved the spec body 2026-11-30; "For any open question do recomended action").
