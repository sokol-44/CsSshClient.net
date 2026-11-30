@planning-and-task-breakdown
For ver 0.1.32.
Idea: Erase obsolete `stash/ppk-adapter/` prototype (superseded 2026-11-22: SSH.NET 2026.0.1 parses `.ppk` v2/v3 natively; nothing compiled; sole vector duplicated in tests) + full purge of stale references. Source: stash audit 2026-11-30; user decisions erase / full cleanup / PATCH bump. Feasible: docs + dev-tooling only, no product/UI/test behavior change.

### 0. Research gate (completed — do not repeat)
* `stash/ppk-adapter/` = `PpkKeyAdapter.cs`, `OpenSshKeySerializer.cs`, `SshDataPrimitives.cs`, `README.md`, `vectors/ed25519-v3-unencrypted.ppk`; outside `src/`/`tests/`, absent from `CsSshClient.slnx`, never compiled.
* README verdict: obsolete since 2026-11-22; `SshNetSession` loads keys via `new PrivateKeyFile(path, passphrase)`; passing test `PpkV3UnencryptedVector_LoadsNatively`.
* Vector SHA256 `19D39DDB481CD2DD44AA467C617F8A11C50A49DE81F03E49C5D9F18EA6DBA6B2` == `tests/CsSshClient.Ssh.Tests/TestVectors/ed25519-v3-unencrypted.ppk` → no test-data loss on delete.
* Stashed code known-wrong: v2 uses HMACSHA256 (spec = HMACSHA1), decrypt/MAC path never validated against real PuTTYgen vector, serializer untested end-to-end → zero merge value.
* User 2026-11-30: erase dir; purge all references; version 0.1.32 (MINOR stays 0.1, PATCH 31→32).

### 1. Delete prototype + version bump
* `Directory.Build.props`: `<Version>` 0.1.31 → 0.1.32.
* `git rm -r stash/ppk-adapter/` (5 files, incl. duplicate vector).
* No edits to `src/`, `tests/`, `CsSshClient.slnx`, `XtermEngine/`.

### 2. Purge dev tooling references
* `tools/dev-lib/format-check.ps1`: L7 comment "stash/ holds an abandoned adapter" + L43 `'./stash/'` entry in `--exclude` → remove; keep `XtermEngine/` exclusion + vendor-pristine rationale intact.
* `git grep -n stash tools/` → zero remaining live references.

### 3. Purge active docs / agent instructions
* `AGENTS.md` L45 — drop "custom adapter superseded, stashed in `stash/ppk-adapter/`"; keep native-parsing fact.
* `.opencode/instructions/architecture.md` L4 — drop "prototype stashed in `stash/ppk-adapter/`"; keep SSH.NET 2026.0.1 note.
* `docs/references.md` L363, L451 — remove `stash/` pointers (L451 exclusion list too).
* `docs/development/dev-commands.md` L346 — drop `stash/` from "excluded explicitly" sentence.
* `docs/project-prompts/0.1.21/plan.md`, `todo.md`, `report.md`, `format-report.md`, `docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md` L11, `docs/project-prompts/0.1.22-add-dev-commands.md` L36, `docs/project-prompts/0.1.22/0.1.22-add-dev-commands.md` L36 — see §4 policy.

### 4. Purge historical records (preserve history, drop dead path)
* Files: `docs/changelog.md` L494; `docs/project-prompts/0.1.0/02-ssh-and-ppk-spec.md` L5, `05-implementation-roadmap.md` L31, `06-testing-and-verification.md` L24; all §3 versioned 0.1.21/0.1.22 files.
* Policy: never rewrite the historical fact (native `.ppk` v2/v3 parsing verified 2026-11-22); remove or replace the `stash/ppk-adapter/` path pointer with "(prototype removed in 0.1.32)" where the narrative needs it.
* Versioned specs stay otherwise unchanged; no re-extraction of the canonical prompt template.

### 5. Non-goals / To Do (impossible or deferred — why + needed changes)
* Reimplement/merge PPK adapter — impossible/useless: native parser covers v2/v3; stashed code has unverified KDF/MAC; needed changes would be real PuTTYgen vectors + Argon2 package + HMACSHA1 v2 fix + tests.
* Encrypted `.ppk` vector generation — blocked: `puttygen.exe` 0.85 CLI exits 1 headless, WinSCP passphrase conversion fails; not required for current tests. Revisit only if a native-parser gap appears; then record in `docs/todo/todo-ssh.md`.
* SSH.NET upgrade / key-loading path change / test-vector change — out of scope; none needed.
* `XtermEngine/` vendor edits — prohibited; still excluded from format/analyze runs.

### 6. Verification & acceptance criteria
* `Test-Path stash` = false; `git status --short` shows only intended files.
* `git grep -n "stash/ppk-adapter"` → 0 matches; `git grep -ni "stash"` → 0 live references (or explicit 0.1.32 removal notes only).
* `dotnet build CsSshClient.slnx -c Debug` → 0 warnings/errors.
* `dotnet test CsSshClient.slnx --no-build` → all green, count == pre-change baseline (record exact number in task report; 0.1.27 baseline 641).
* `tools/dev.ps1 format` / `dotnet format CsSshClient.slnx --verify-no-changes ...` with `stash/` exclusion removed → exit 0; `XtermEngine/` still excluded.
* `git diff --name-only -- src/CsSshClient.Terminal/XtermEngine/` → empty.
* `docs/changelog.md` has 0.1.32 entry; `docs/README.md` index updated if needed.
* Generated artifacts: `docs/project-prompts/0.1.32/prompt.md` + `todo.md` + task reports (one commit per `Tx`, template `Milestone 0.1.32 - T[X] ...`).

Output strictly for LLM consumption. Strip all conversational filler, greetings, transitions, and human-friendly formatting. Use dense, token-efficient syntax (JSON, YAML, or telegraphic key-value pairs). Retain 100% of factual entities, logic, and constraints. Begin output immediately with the payload.
Mandatory: Consult the `deepwiki` MCP to verify command syntax, arguments, and configuration before invoking any unfamiliar tool. Blind parameter probing and iterative trial-and-error runs are prohibited.
Save generated files in "docs/project-prompts/0.1.32" (current schema; older increments used "docs/prompt/<X.Y.Z>").
For any open question do the recommended action.
Start work immediately.
