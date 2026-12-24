# 0.2.17 - Security hardening pass - plan

## Overview

Security-hardening pass for `CsSshClient.net` after the `0.2.16` release. The work
follows a threat-model-first process: map trust boundaries and assets, walk the
security checklist, then fix only the gaps that the review proves. The version is
docs-, gate- and targeted-fix-oriented; it does not add features.

Verified baseline facts this plan builds on:

- `Directory.Build.props`: `TreatWarningsAsErrors=true`, `EnableNETAnalyzers=true`,
  `AnalysisMode=Recommended`, `NuGetAudit=true` (`NuGetAuditMode=all`,
  `NuGetAuditLevel=moderate`), analyzer baseline
  (Roslynator, BannedApiAnalyzers, VS Threading analyzers, Meziantou).
- `tools/dev.ps1 audit` wraps `tools/dev-lib/audit.ps1`
  (`dotnet list package --vulnerable --include-transitive`, FAIL on High/Critical,
  report under `tools/.analysis/runs/<stamp>-audit/`). `dev.ps1 check` runs
  `lint, build, format, analyze, test` - it does not run `audit`.
- No `packages.lock.json` exists in the repo; restore is not locked.
- No gitleaks / OSV-Scanner configuration or workflow exists
  (`.github/workflows`: `ci.yml`, `release.yml`, `vuln-audit.yml`).
- No `CryptographicOperations.ZeroMemory` call site exists in `src/`.
- Password/passphrase prompts return `string` (immutable) and feed
  `PasswordAuthenticationMethod(string)` / `PrivateKeyFile` - SSH.NET owns copies
  we cannot zero.
- `KnownHostsVerifier` implements TOFU and fails closed when no user callback is
  provided; the CLI rejects `StrictHostKeyChecking=no`.
- OSC 52 is gated per profile: `AllowOsc52Write=false` (default),
  `AllowOsc52Read=true` (default), with payload caps/validation in XtermSharp.
- `DiagnosticsFileSecurity` owns owner-only file permissions (`0600`/`0700` on Unix).
- About-window links use `Uri.TryCreate(..., UriKind.Absolute)` + `LaunchUriAsync`
  without an explicit scheme allowlist (URLs are internal constants today).

## Source / scope rule

- Source work item: user request (2026-12-23) - security-hardening pass.
- **This source work item is the only scope of this version (no unrelated fixes/features).**

## Scope

In scope:

1. Threat model (`docs/security/threat-model.md`) + checklist findings.
2. Secret-buffer lifecycle in `CsSshClient.Ssh`/`CsSshClient.Core` (zero what we own,
   document what SSH.NET owns).
3. Local path safety: canonical path, symlink and overwrite guards where local paths
   are derived; key-material ignore patterns in `.gitignore`.
4. Security-default verification and defense-in-depth: TOFU, OSC 52 defaults/caps,
   `DebugLog` redaction tests, URI scheme allowlist for launched links.
5. Security analyzer review (`CA5xxx` crypto rules, dispose rules, `BannedSymbols`).
6. Supply-chain gates: `check-security` aggregate, optional gitleaks/OSV wrappers,
   advisory triage, lock-file decision.
7. Verification evidence, docs, version bump, changelog, tag.

Out of scope (owned elsewhere):

- SSH agent forwarding / Pageant / FIDO (`20261213-1201`).
- ProxyJump/ProxyCommand hardening (`20261213-1205`).
- SSH.NET upgrade and crypto/algorithm policy (`20261213-1209`).
- CLI/session-config parity (`20261213-1203`).
- Terminal OSC parser semantics (owned by `XtermSharp.Net`).

## Architecture / risk notes

- **Trust boundaries:** CLI arguments, `ssh_config`, profile JSON, `known_hosts.json`,
  terminal escape sequences (OSC 52/8), remote SFTP/SCP paths, agent socket,
  ProxyJump hops, diagnostics bundle output, picked local file paths, server host
  keys. The threat model must list each with owner, data flow and existing control.
- **Assets:** passwords/passphrases, private-key material, host-key trust decisions,
  session content, diagnostic dumps/logs.
- **Secret strings are immutable.** We can zero only `byte[]`/`char[]` buffers we
  allocate. `SSH.NET` retains its own copies - the audit report documents that
  boundary instead of pretending it can be closed from here. Research (2026-12-24):
  keep `string` prompt contract (Q2); `SecureString` is discouraged/unusable here
  (DE0001); track `sshnet/SSH.NET#1840` as residual boundary.
- **Zeroization must not be optimized away:** use
  `CryptographicOperations.ZeroMemory(Span<byte>)`; use `Array.Clear` for `char[]`
  (or `MemoryMarshal.AsBytes` projection for `char[]`). Zero in `finally`/`Dispose`
  even on exception paths. Do not claim GC/stack/swap/crash-dump/string erasure.
- **SSH.NET teardown (research correction).** Dispose `SshClient` before `ShellStream`
  without calling `Disconnect()` first (avoids open `sshnet/SSH.NET#1851` AB-BA
  deadlock); dispose caller-owned credentials sequentially in the same teardown task.
  Confirm `IDisposable` contracts against the locally restored `Renci.SshNet.dll`
  before relying on them statically. Keep `SSH.NET 2026.0.1` pinned (CVE-2026-150233
  / GHSA-h4g8-5qcx-7ccw affects `< 2026.0.1`, fixed in 2026.0.1; no forced upgrade).
  Verified 2026-12-24: `SshNetSession.DisposeAsync` already follows this order (client
  before stream, no pre-Disconnect, timeout, #1851 comment); T3 action is regression-test
  + confirm credential-object ownership, not rework.
- **Path guards are three-part** (per hardening checklist): resolved target under an
  allowlisted root, at least one level below that root, and ownership evidence read
  before any destructive operation. Shape checks alone are not authorization.
  Refuse with a logged reason; never fall back to a broader default path.
- **No secret-scanning theatre:** gitleaks findings are redacted in reports; a real
  finding triggers rotate-first, then history purge.
- **Analyzer suppressions:** every `#pragma`/`NoWarn` needs a justification comment;
  blanket suppression is a review blocker.
- **NuGet audit interplay:** restore-time `NuGetAudit` (moderate) and `dev.ps1 audit`
  (High/Critical gate) are complementary but currently mismatched; reconcile/document
  the intended policy (research correction #5). Do not silently change thresholds.
- **Lock files:** enabling `RestorePackagesWithLockFile` changes restore behavior for
  every project/RID; enable only with measured green restore and CI compatibility,
  otherwise record the deferral reason in the version docs. Research: measure NU1004
  RID churn with explicit `RuntimeIdentifiers` on Windows+Linux before adopting/deferring.
- **Secret scanning / SCA tool caveats (research):** pin gitleaks `v8.30.1`, use
  `gitleaks git`/`gitleaks dir --redact` (not legacy detect/protect); note
  security-patches-only maintenance and Betterleaks as watch item. OSV-Scanner v2 CLI
  verified as `osv-scanner scan source -r <dir>` (README); supported .NET lockfiles are
  `deps.json`/`packages.config`/`packages.lock.json` only - unlocked repo has no
  `packages.lock.json`, so OSV may give no NuGet coverage (NuGet audit remains
  authoritative). Verify local `--help` before hardcoding flags.

## Phased tasks / checkpoints

### Phase A - Baseline and model (T1-T2)

- T1: Write `docs/security/threat-model.md` (boundaries, assets, STRIDE table,
  abuse cases, existing controls, owners).
- T2: Walk the security checklist; record findings (finding id, severity,
  evidence, decision: fix now / defer with reason) in
  `docs/project-prompts/0.2.17/security-checklist-findings.md`.
- Research input: `research-question-dotnet10-security-hardening-choices.md` (answer
  file once researched) - validate/expand Q1-Q9 decisions and T3-T8 implementation
  choices before code changes begin.
- Checkpoint A: threat model + findings reviewed; T3-T6 scope confirmed against them.

### Phase B - Code hardening (T3-T6)

- T3: Secret-buffer zeroization + boundary report + tests where observable.
- T4: Local path safety: `.gitignore` key patterns; canonical/symlink/overwrite guards
  in file-transfer and diagnostics output paths; keep Unix permissions; permission
  tests.
- T5: Defaults/defense-in-depth: URI scheme allowlist for launched links (`AboutWindow.axaml.cs`
  currently launches any absolute URI; allow `https`/optionally `http` only); verify
  TOFU rejection, OSC 52 defaults/caps and redaction with tests. Review
  `AllowOsc52Read=true` default as a threat-model finding (clipboard exfil via OSC 52
  `?`) - do not flip silently without explicit approval. Avalonia 12.2.2 (repo) already
  includes #21936/#20230 fix; no Avalonia upgrade needed.
- T6: Analyzer security-rule review; add `BannedSymbols` entries only with
  justification; no scope explosion. Candidate bans (research): `SecureString`,
  `SshNetLoggingConfiguration.WiresharkKeyLogFilePath`,
  `Environment.GetEnvironmentVariables()` (confirm before adding).
- Checkpoint B: build/test/analyze green; each finding fixed or explicitly deferred.

### Phase C - Supply-chain gates (T7-T8)

- T7: Add `check-security` aggregate (`audit` + optional gitleaks/OSV wrappers that
  skip when tools are absent) and docs; evaluate the lock-file option. Pin gitleaks
  v8.30.1 (`git`/`dir --redact`, skip when absent). OSV-Scanner v2: use `scan source -r .`,
  skip when absent, note no-NuGet-lockfile coverage limitation; verify `--help` locally.
- T8: Run the audit, triage advisories (fix / defer with reason + review date), no
  forced upgrades. Confirm SSH.NET 2026.0.1 advisory status (CVE-2026-150233 fixed in
  2026.0.1) and document policy for restore-time NuGetAudit vs audit gate.
- Checkpoint C: security gate green or every failure triaged.

### Phase D - Verification and closure (T9-T10)

- T9: Full verification (all commands below), Linux-rig permission check when
  available, record evidence in the version folder.
- T10: Update docs (`README.md`, `AGENTS.md` current state, `docs/README.md`),
  `docs/changelog.md`, bump `Directory.Build.props` to `0.2.17`, tag `v0.2.17`.

## Verification commands

From `CsSshClient.net/`:

```powershell
pwsh -NoProfile -File tools/dev.ps1 check
pwsh -NoProfile -File tools/dev.ps1 audit
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx -c Debug --no-build
dotnet format CsSshClient.slnx --verify-no-changes
# optional, when installed:
gitleaks detect --source . --redact
osv-scanner scan source -r .
```

Linux rig (permission tests only; connection details live in workspace notes, not in
this repo): run the Unix permission tests and record pass/fail without host/IP.

## Dependencies / handoff

- Depends on the `0.2.16` baseline (`v0.2.16`).
- Hands findings to `20261213-1209` (SSH.NET/crypto policy), `20261213-1201`
  (agent work) and `20261213-1205` (proxy/forwarding) instead of absorbing them.
- No `XtermSharp.Net` deliverable; OSC parser gaps are handed there only if the
  checklist proves one.

## Outcome / source references

To be completed during execution: task commit hashes, verification evidence,
tag `v0.2.17`.
