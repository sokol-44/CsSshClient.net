# 0.1.9 Plan - session & identity management

Source spec: `docs/project-prompts/0.1.9-add-session-identity-management.md`.
Backward-compatible schema (stay 0.1.x): old single PrivateKeyPath loads; new IdentityFiles saves.

## Scope (pragmatic)
1. Multi-identity profiles: IdentityFiles ordered list; load migrates single->list; save writes list.
2. Agent + multiple keys tried in sequence (agent first); IdentitiesOnly semantics.
3. ssh config import parser (read-only, on-demand): Host blocks for HostName/Port/User/IdentityFile/IdentityAgent; unsupported directives reported.
4. Certificate auth: offer -cert.pub next to identity (best-effort, SSH.NET surface verified).
5. Pageant WM_COPYDATA: SKIPPED (complex native protocol) -> documented gap.
6. Known-hosts management UI: SKIPPED (UI-heavy) -> documented gap.
7. Session export/import JSON: reuse JsonSessionStorage; non-secret metadata only; upsert collision policy.

## Tasks
- T1 IdentityFiles schema + migration (Core).
- T2 SshNetSession multi-key + IdentitiesOnly.
- T3 ssh config parser + tests.
- T4 cert offer path (best-effort).
- T5 export/import service + tests.
- T6 verification.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.