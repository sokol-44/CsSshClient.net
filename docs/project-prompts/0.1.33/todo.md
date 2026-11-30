# Task Log: 0.1.33 — SSH.NET Client Feature Parity (algorithm surface + multi-identity)

Spec: `docs/project-prompts/0.1.33-add-sshnet-client-feature-parity.md`
Plan: `docs/project-prompts/0.1.33/plan.md`

## T1 — algorithm preference lists [x]
- [x] `SessionProfile`: `KexAlgorithms`, `MACs`, `HostKeyAlgorithms` (`IReadOnlyList<string>`, empty = default) + JSON round-trip
- [x] `CommandLineParser`: `-o KexAlgorithms=`, `-o MACs=`, `-o HostKeyAlgorithms=` whitelist + list syntax validation; `-o` later wins; Usage updated
- [x] `CommandLineOptions`/`ToProfile`: carry all three lists
- [x] `SshNetSession.ApplyAlgorithmPreferences`: validate-then-reorder `KeyExchangeAlgorithms`, `HmacAlgorithms`, `HostKeyAlgorithms`; unknown name → `ArgumentException` before TCP; no partial mutation
- [x] Diagnostics level 2: negotiated kex/host key/cipher/MAC from `client.ConnectionInfo`
- [x] Desktop `QuickConnectViewModel` + `MainWindowViewModel` wiring
- [x] Tests: parser happy/unhappy, reorder/no-partial-mutation, JSON legacy default, VM mapping; version bump to 0.1.33
- Verification: build 0 warnings, 0 errors; tests 661/661 green (Core 94, Ssh 113, Terminal 373, Desktop 81)

## T2 — ordered multi-identity CLI [x]
- [x] `CommandLineOptions.IdentityFiles`; repeated `-i` accumulates in order (replaces last-wins)
- [x] Map to `SessionProfile.IdentityFiles`; `PrivateKeyPath` legacy fallback unchanged; agent-first/IdentitiesOnly behavior unchanged
- [x] CLI `-o IdentityFile=` (accumulates) and `-o IdentitiesOnly=yes|no` added (OpenSSH parity)
- [x] Desktop startup wiring (`MainWindowViewModel` → `QuickConnectViewModel`)
- [x] Tests: accumulation order, precedence, `ToProfile` mapping, missing key fails fast before TCP
- Verification: build 0 warnings, 0 errors; tests 670/670 green (Core 98, Ssh 116, Terminal 373, Desktop 83)

## T3 — docs + final verification [ ]
- [ ] Update `docs/usage.md`, `docs/changelog.md`, `AGENTS.md` Current State, `docs/todo/todo-command-line.md`
- [ ] Gap register `docs/todo/todo-sshnet-only.md` with why/estimate/recommendation (SSH.NET-only features, no tasks)
- [ ] Rig/conformance/fuzz unchanged (39/39, 76/76, 5/5); add new `-o` keys to fuzz dictionary if parser surface changed
- [ ] Final build/test, `git diff --check`, one commit per task
- Verification: spec §6 acceptance criteria all met
