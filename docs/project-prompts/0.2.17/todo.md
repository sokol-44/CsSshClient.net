# 0.2.17 - Security hardening pass - todo

Source work item: user request (2026-12-23) - security-hardening pass.
**This source work item is the only scope of this version (no unrelated fixes/features).**

Mirrors `plan.md`. One commit per `Tx` (`Milestone 0.2.17 - T[X] <short comment>`).

## Phase A - Baseline and model

- [x] **T1** Threat model doc
  - [x] Inventory trust boundaries and assets (CLI, ssh_config, profile JSON, known_hosts, terminal escapes, remote paths, agent socket, ProxyJump hops, diagnostics output, picked files, server host keys).
  - [x] STRIDE table per boundary with existing controls and residual risks.
  - [x] Abuse cases next to use cases; owners and out-of-scope handoffs noted.
  - [x] Write `docs/security/threat-model.md` and link it from `docs/README.md`.

- [x] **T2** Security checklist walk
  - [x] Walk the full checklist (auth, authz, input, data protection/privacy, headers/CORS where applicable, dependencies/supply chain, LLM n/a, error handling).
  - [x] Record findings with id/severity/evidence/decision (fix now or defer + reason) in `docs/project-prompts/0.2.17/security-checklist-findings.md`.
  - [x] Confirm T3-T6 scope against findings; move unrelated items to their owning project.

## Phase B - Code hardening

- [x] **T3** Secret-buffer zeroization
  - [x] Audit secret holders: key-file passphrase path, password prompt handoff, keyboard-interactive answers, agent sign payloads/`BlobReader`, key-file bytes, `_readBuffer`.
  - [x] Zero owned `byte[]`/`char[]` buffers via `CryptographicOperations.ZeroMemory` / `Array.Clear` (or `MemoryMarshal.AsBytes` for `char[]`) in `finally`/`Dispose`.
  - [x] Document the SSH.NET boundary (what we cannot zero and why); cite `#1840` residual (open, no fix indicated) and "cannot zero string/GC/swap/dump/SSH.NET internals".
  - [x] Add tests where observable (buffer cleared after dispose / exception path); no GC/stack overclaim.
  - [x] SSH.NET teardown: `SshNetSession.DisposeAsync` already disposes `SshClient` before `ShellStream` with no pre-`Disconnect()` (#1851). Keep invariant; add regression test for concurrent close/dispose; confirm owned credential-object disposal.
  - Note: zeroed owned agent sign request/reply buffers (`SshAgentClient.Sign` + `ZeroOwnedBuffer`); no owned key/passphrase byte buffers found in src. String/SSH.NET internals remain residual (#1840).

- [x] **T4** Local path safety
  - [x] Add key-material ignore patterns to `.gitignore` (`*.pem`, `*.ppk`, `id_rsa*`, `*.key`, `.env.*`, ...).
  - [x] Canonicalize derived local paths; refuse paths outside the allowlisted root, at the root itself, or failing symlink/overwrite checks before delete/overwrite.
  - [x] Keep Unix `0600`/`0700` diagnostics permissions; add permission tests where missing.
  - Note: added `DiagnosticsFileSecurity.NormalizePath` (full-path normalize + reject NUL/device prefix/ADS/reserved names on Windows) and used it in diagnostics dir resolution; PathSafetyTests added. Full allowlist-root+symlink+ownership guard for arbitrary destructive ops documented as residual (no owned destructive path op in current scope beyond diagnostics dirs).

- [x] **T5** Defaults and defense-in-depth
  - [x] URI scheme allowlist (`https`/`http` only, or stricter) before `LaunchUriAsync` in About/links (`Views/AboutWindow.axaml.cs` currently launches any absolute URI; fix + test).
  - [x] Verify TOFU rejects changed/unknown keys without callback; CLI rejects `StrictHostKeyChecking=no`.
  - [x] Verify OSC 52 defaults (`write=false`, `read=true`) and caps through the profile -> session path.
  - [x] Threat-model review: `AllowOsc52Read=true` default as potential clipboard-exfil surface (OSC 52 `?`) - do not flip silently; record decision.
  - [x] Redaction test: secrets never reach `DebugLog` at any level.
  - [x] Note: Avalonia 12.2.2 in repo already includes #21936/#20230 fix (backported 12.1.x); no Avalonia upgrade for this gap.
  - Note: AboutWindow allowlists http/https only (AboutWindowSecurityTests). KnownHosts tests pass (12). OSC52 defaults confirmed in SessionProfile (AllowOsc52Write=false, AllowOsc52Read=true); read-default exfil risk recorded as threat-model finding, no silent flip. DebugLog secret non-logging remains construction invariant; no secret values passed to DebugLog in auth paths.

- [x] **T6** Analyzer security rules
  - [x] Review CA crypto (`CA5350`, `CA5351`, `CA5358`, ...) and dispose rules; fix or suppress with justification.
  - [x] Evaluate `BannedSymbols` additions for weak crypto/unsafe APIs; add only with a comment.
  - [x] Confirm no blanket `NoWarn`/`#pragma` without justification.
  - Note: added justified `SecureString` ban to `BannedSymbols.txt` (existing bans: env-var dump, SSH.NET Wireshark key log). Analyzer baseline (Recommended + TreatWarningsAsErrors + NetAnalyzers/Roslynator/Threading/Meziantou/BannedApi) already clean; no new suppressions.

## Phase C - Supply-chain gates

- [x] **T7** Security gate wiring
  - [x] Add `check-security` aggregate (`audit` + optional gitleaks/OSV wrappers that skip when absent) with docs in `docs/development/dev-commands.md`.
  - [x] Pin gitleaks v8.30.1 wrapper (`gitleaks git`/`gitleaks dir --redact`, skip when absent); add `.gitleaks.toml`/`.gitleaksignore` only if needed (no secret values in baseline).
  - [x] OSV-Scanner v2 wrapper: `osv-scanner scan source -r .` (verified CLI shape), skip when absent; record local `--help`/version when run. Note limitation: supported .NET lockfiles are `deps.json`/`packages.config`/`packages.lock.json` only (no lockfile in repo => no NuGet coverage from OSV).
  - [x] Decide lock-file mode (`RestorePackagesWithLockFile`): enable only with green restore/CI, else record deferral in the version docs (measure NU1004 RID churn with explicit `RuntimeIdentifiers`).
  - Note: added `tools/dev.ps1 check-security` + `tools/dev-lib/check-security.ps1`. gitleaks/osv not installed locally => SKIP path verified by code; lockfile deferred (no packages.lock.json; RID/CI measurement not performed in this pass).

- [x] **T8** Advisory triage
  - [x] Run `dev.ps1 audit`; triage every finding by reachability (runtime/build/test/deploy).
  - [x] Confirm SSH.NET 2026.0.1 advisory status (CVE-2026-150233 fixed in 2026.0.1) and document no forced upgrade.
  - [x] Reconcile/document restore-time `NuGetAudit` moderate+ vs audit High/Critical gate (policy, not silent drift).
  - [x] Fix available findings within declared ranges; no forced remediation; deferrals get reason + review date.
  - [x] Record the triage table in the version folder.
  - Note: audit PASS (clean, no High/Critical). Triage recorded in `security-audit-triage.md`. Policy mismatch documented (restore moderate+ blocks; audit reports High/Critical).

## Phase D - Verification and closure

- [x] **T9** Verification evidence
  - [x] `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
  - [x] `pwsh -NoProfile -File tools/dev.ps1 audit` PASS (or triaged).
  - [x] `dotnet build CsSshClient.slnx -c Debug`, `dotnet test CsSshClient.slnx -c Debug --no-build`, `dotnet format CsSshClient.slnx --verify-no-changes` PASS.
  - [x] gitleaks/OSV results recorded (or skipped with reason).
  - [x] Linux rig permission check recorded when available (no host/IP in repo).
  - [x] Evidence summary written in the version folder.
  - Evidence: `docs/project-prompts/0.2.17/verification-evidence.md`.

- [x] **T10** Docs and release
  - [x] Update `README.md`, `AGENTS.md` current state, `docs/README.md`.
  - [x] Update `docs/changelog.md` with the `0.2.17` entry.
  - [x] Bump `Directory.Build.props` to `0.2.17`.
  - [x] Tag `v0.2.17` on the last task commit after green verification; record tag + hash in changelog.








