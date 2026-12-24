# 0.2.17 Security checklist findings

Date: 2026-12-24
Scope: CsSshClient.net (desktop SSH client, .NET 10 / Avalonia 12 / SSH.NET 2026.0.1)
Method: security-and-hardening checklist + code inspection (no code changes in T2).

## Summary

| ID | Severity | Finding | Decision |
|---|---|---|---|
| F-001 | High | `AboutWindow.axaml.cs` launches any absolute URI with no scheme allowlist | Fix now (T5) |
| F-002 | High | No owned secret-buffer zeroization in `src/` (0 `CryptographicOperations.ZeroMemory` call sites); passwords/passphrases/agent payload buffers remain in managed memory longer than needed | Fix now (T3), residual SSH.NET/string boundary documented |
| F-003 | Medium | Local derived paths (file transfer, config/log/dump paths) lack explicit canonical-root + symlink/reparse-point + min-depth/ownership guard before destructive/read/write ops | Fix now (T4) for owned paths; residual TOCTOU without native handle/openat P/Invoke documented |
| F-004 | Medium | `NuGetAudit` restore-time gate is `moderate` (fails build under TreatWarningsAsErrors) while `tools/dev-lib/audit.ps1` fails only on High/Critical; policy mismatch | Fix now (T8) by documenting/aligning policy |
| F-005 | Medium | No secret scanning / OSV-SCA wrapper in dev gate; no lockfile | Fix now (T7) with optional gitleaks/OSV wrappers (skip when absent); lockfile = measured decision |
| F-006 | Medium | `AllowOsc52Read=true` default allows remote terminal to request clipboard read (OSC 52 `?`) if terminal stack honors it; exfil surface | Threat-model review now (T5); do not flip default silently without explicit approval |
| F-007 | Low | `.gitignore` does not explicitly ignore key-material patterns (`*.pem`, `*.ppk`, `id_rsa*`, `*.key`, `.env*`) beyond existing rules | Fix now (T4) |
| F-008 | Low | No explicit `BannedSymbols` entries for weak crypto / `SecureString` / secret-leak-prone APIs (file is minimal) | Fix now (T6) only where justified |
| F-009 | Info | `SshNetSession.DisposeAsync` already follows #1851-safe order (client before stream, no pre-Disconnect, timeout) | Keep invariant; add regression test (T3/T5 tests) |
| F-010 | Info | SSH.NET 2026.0.1 advisory CVE-2026-150233/GHSA-h4g8-5qcx-7ccw affects `<2026.0.1`, fixed in 2026.0.1 | No upgrade forced (T8) |
| F-011 | Info | SSH.NET #1840 (open, no fix indicated) plaintext password copies in managed memory / serialized auth packets | Residual; document boundary (T3) |
| F-012 | Info | Avalonia #20230/#21936 (xdg-open escaping) fixed and backported 12.1.x; repo uses Avalonia 12.2.2 | No action |

## Checklist walk

### Threat modeling
- [x] Trust boundaries/assets/STRIDE/abuse cases documented (`docs/security/threat-model.md`, T1).

### Pre-commit / secrets
- [x] No secrets committed observed by inspection (no real keys/passwords in source). `git diff --cached` secret-pattern scan not executed in T2 (no staged changes) - command recorded for T9/T7 gate.
- [ ] `.gitignore` covers `.env`, `*.pem`, `*.key` explicitly (currently missing key-material patterns). -> F-007 / T4.
- [x] No `.env` committed; no `.env.example` needed (desktop app, no env-secret contract).

### Authentication / sessions
- N/A web password hashing / session cookies (desktop SSH client; remote auth is SSH).
- [x] Password/passphrase prompts are not persisted; `SessionExportService` exports non-secret metadata only ("Never exports key material or passphrases").
- [x] Secret prompt dialog masks input (`SecretPromptDialog`).
- [x] TOFU host-key verification (`KnownHostsVerifier`), fails closed when no callback; `StrictHostKeyChecking=no` rejected by CLI (`CommandLineParser`).
- Residual: SSH.NET password/private-key internals retain copies (#1840) - F-011.

### Authorization / access control
- N/A multi-user web authorization/IDOR.
- [x] File transfer / shell actions are explicit user operations against user-selected connection/profile; no hidden privilege escalation path identified in T2.
- [ ] Local destructive path operations need containment guard (see F-003).

### Input validation / output encoding
- [x] CLI/config parsing validates/normalizes values; rejects unsupported `StrictHostKeyChecking=no`.
- [x] OSC 52 payload capped/validated in terminal stack (per baseline/research); write disabled by default.
- [ ] URI launched to OS must be scheme-allowlisted - F-001.
- [ ] Local path canonical containment before sensitive file operations - F-003.
- N/A SQL/HTML SSRF server-side URL fetch (no web server; no server-side URL fetch feature found in T2 scope).

### Security headers / CORS / cookies
- N/A (desktop app, no HTTP response surface / browser CORS boundary).

### Data protection / privacy
- [x] DebugLog is redaction-by-construction oriented; diagnostics sanitization/anonymization exists (`DiagnosticBundleService`).
- [x] Diagnostics files use owner-only Unix perms (`DiagnosticsFileSecurity`, 0600/0700); Windows best-effort.
- [x] Export/import excludes secrets.
- [ ] Confirm with tests that secrets do not reach DebugLog/bundle (T5).
- Residual: process memory/crash dumps may contain secrets - documented in threat model.

### Dependencies / supply chain
- [x] `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`; `TreatWarningsAsErrors=true`.
- [x] `tools/dev.ps1 audit` exists (High/Critical fail). 
- [ ] Policy mismatch (moderate vs High/Critical) - F-004.
- [ ] No gitleaks/OSV wrappers; no lockfile - F-005.
- [x] Pinned key dependency: SSH.NET 2026.0.1 (no forced upgrade; CVE-2026-150233 fixed in 2026.0.1).

### AI / LLM
- N/A (no LLM features).

### Error handling / logging
- [x] DebugLog has levels and sanitization paths; no obvious secret logging in inspected auth flow (secrets not passed to logs).
- [ ] Add redaction regression test (T5).

## Confirmed code evidence (T2)

- `src/CsSshClient.Desktop/Views/AboutWindow.axaml.cs`: `Uri.TryCreate(url, UriKind.Absolute, out var uri)` then `LaunchUriAsync(uri)`; no scheme allowlist.
- `src/CsSshClient.Ssh/SshNetSession.cs`: `DisposeAsync` disposes client before stream, no pre-Disconnect, timeout; comment references #1851.
- `src/CsSshClient.Ssh/PromptPasswordAuthenticationMethod.cs`: password passed as `string` to SSH.NET `PasswordAuthenticationMethod`; no owned-buffer zeroization.
- `src/` contains no `CryptographicOperations.ZeroMemory` usage.
- `tools/dev-lib/audit.ps1`: `dotnet list package --vulnerable --include-transitive`; fails on High/Critical.
- `.gitignore`: no explicit `*.pem`, `*.ppk`, `id_rsa*`, `*.key`, `.env*` patterns.

## Out of scope / handoffs

- SSH agent forwarding/Pageant/FIDO/sk-* (1201).
- ProxyJump/ProxyCommand robustness (1205).
- SSH.NET crypto-policy/algorithm overhaul (1209).
- XtermSharp parser/OSC internals (upstream) except host-side defaults/handling.
