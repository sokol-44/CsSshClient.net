# Implementation questions / choices - 0.2.17

Source: user request (2026-12-23) - security-hardening pass.
Selections marked `[x]` are the recommended option recorded during preparation;
confirmed/expanded by research answer `research-question-dotnet10-security-hardening-choices-answer.md` (2026-12-24).

## Research outcome (2026-12-24)

Answer file: `research-question-dotnet10-security-hardening-choices-answer.md`.

Decision matrix (all keep):

| Decision | Verdict | Evidence (from answer) |
|---|---|---|
| Q1 full pass (threat model + checklist + targeted fixes + supply-chain gates) | Keep | Closes high-ROI gaps (LaunchUriAsync allowlist, SSH.NET #1851 teardown, path guard, scanners) with no UX/CI/upgrade creep. |
| Q2 keep `string` prompt contract; zero only owned `byte[]`/`char[]`; document SSH.NET boundary | Keep | `string` cannot be safely zeroed; `SecureString` unencrypted/discouraged (DE0001); SSH.NET retains copies (#1840). |
| Q3 lasting `docs/security/threat-model.md` | Keep | Matches OWASP ASVS 5.0.0 emphasis on documented security decisions/residual risks. |
| Q4 separate `check-security` (not in `check`) | Keep (document NuGetAudit overlap) | Keeps inner-loop `check` offline/deterministic; online `dotnet restore` already runs `NuGetAudit` moderate+ under `TreatWarningsAsErrors=true`. |
| Q5 gitleaks as secret scanner | Keep (watch Betterleaks) | gitleaks v8.30.1 (MIT) covers `git`/`dir --redact`; security-patches-only maintenance noted; evaluate Betterleaks after v2 CLI stabilizes. |
| Q6 optional OSV-Scanner wrapper beside NuGet audit | Keep (verify v2 CLI locally) | Optional Apache-2.0 second opinion; verify exact v2 flags and unlocked-NuGet parsing locally (evidence gap). |
| Q7 evaluate lock-file mode with measured evidence | Keep | Measure cross-OS NU1004 RID churn before adopting/deferring `RestoreLockedMode`; declare explicit `RuntimeIdentifiers` in the spike. |
| Q8 keep `AnalysisMode=Recommended`; triage crypto/dispose rules; justified `BannedSymbols` | Keep | Explicit `.editorconfig` pins + narrow `BannedSymbols.txt` (incl. `SecureString`) avoid warning flood under `TreatWarningsAsErrors=true`. |
| Q9 test zeroization via internals access or minimal internal hook | Keep | Deterministically verifies owned buffer erasure without overclaiming GC/stack wiping. |

Five targeted corrections to carry into implementation (answer):

1. **SSH.NET upgrade not forced.** CVE-2026-150233 / GHSA-h4g8-5qcx-7ccw (SCP traversal, CVSS 6.0 Medium, published 2026-12-15) affects `< 2026.0.1` and is fixed in `2026.0.1`; keep pinned unless a new advisory applies.
2. **SSH.NET teardown order.** Dispose `SshClient` before `ShellStream` without calling `Disconnect()` first (avoids open `sshnet/SSH.NET#1851` AB-BA deadlock); dispose caller-owned credentials sequentially in the same teardown task. Track `#1840` (password plaintext copies) as residual boundary.
3. **gitleaks pin/maintenance.** Pin/wrap `gitleaks v8.30.1` (MIT), `--redact`; security-patches-only maintenance in 2026, author shifting focus to Betterleaks (watch item, do not adopt v2 churn now). Use `gitleaks git`/`gitleaks dir` (not legacy `detect`/`protect`).
4. **OSC 52 read default is a threat-model finding.** `AllowOsc52Read=true` default must be explicitly reviewed as a potential clipboard-exfiltration surface (OSC 52 `?` read); do not flip silently in 0.2.17 - document finding and request explicit approval for behavior change.
5. **Audit threshold mismatch.** Reconcile `NuGetAuditLevel=moderate` (restore-time, breaks under `TreatWarningsAsErrors=true`) vs `tools/dev.ps1 audit` High/Critical gate; document the intended policy.

Evidence gaps - verified 2026-12-24 (local + GitHub/docs):

- OSV-Scanner: not installed locally. v2 CLI (google/osv-scanner README) is `osv-scanner scan source -r <dir>`; supported .NET lockfiles are `deps.json`, `packages.config`, `packages.lock.json` (no `*.csproj` / `Directory.Packages.props`). Repo has no `packages.lock.json` => OSV may produce no NuGet findings on this repo; NuGet audit remains authoritative. T7: optional wrapper, skip when absent, verify `--help` on runner before hardcoding flags.
- .NET 10 `AnalysisMode=Recommended`: verified from local SDK 11.0.101 `analysislevel_10_recommended.globalconfig` (10.0.404/405 also installed). Security rules present as warning in 10_recommended include CA2101,CA3061,CA3075-3077,CA3147,CA5350,CA5351,CA5359,CA5360,CA5363-5366,CA5368-5374,CA5379,CA5384,CA5385,CA5397. Not in 10_recommended (and not in 10_default): CA2000,CA2002,CA3001-3012,CA5358,CA5400-5403 (explicitly checked). T6: pin required rules in `.editorconfig`, do not assume CA3000/CA5401 are enabled.
- `sshnet/SSH.NET#1840`: **open** (created 2026-09-29, 0 comments, no assignee) - password auth leaves plaintext copies (method buffer + serialized `SSH_MSG_USERAUTH_REQUEST`/packet buffers); no fix indicated. Residual boundary.
- `sshnet/SSH.NET#1851`: **open** (2026-10-20) - `ShellStream.Dispose` vs `SSH_MSG_CHANNEL_CLOSE` AB-BA deadlock. Local `SshNetSession.DisposeAsync` already disposes `SshClient` before `ShellStream` with no pre-`Disconnect()` and timeout (comment cites #1851); keep invariant, add regression test.
- Avalonia: repo uses **Avalonia 12.2.2** (`CsSshClient.Desktop.csproj`), not 12.1.6. `AvaloniaUI/Avalonia#20230` closed completed 2026-08-12; PR `#21936` merged 2026-08-12 with label `backported-12.1.x` (fix: pass URI directly to xdg-open). 12.2.2 is on/after backport line => #20230 fix included. No Avalonia upgrade needed for #20230.
- Local code gap confirmed: `Views/AboutWindow.axaml.cs` launches any absolute URI with no scheme allowlist (`Uri.TryCreate` + `LaunchUriAsync` only) - T5 action.
- Policy gap confirmed: `NuGetAudit` moderate+ + `TreatWarningsAsErrors=true` at restore/build vs `tools/dev-lib/audit.ps1` High/Critical-only gate (`dotnet list package --vulnerable --include-transitive`) - T8/T4 action to document/align.

Impossible in pure managed .NET (residual risk, document - do not invent): safe zeroing of `System.String`; preventing GC/JIT/register copies or OS swap/pagefile/hibernation/crash-dump capture; erasing SSH.NET internal plaintext copies; atomic `openat2`/`O_NOFOLLOW`/`unlinkat` path confinement (TOCTOU window remains without native P/Invoke).

Links (from answer): https://github.com/sshnet/SSH.NET ; https://github.com/sshnet/SSH.NET/issues/1840 ; https://github.com/sshnet/SSH.NET/issues/1851 ; https://github.com/sshnet/SSH.NET/security/advisories/GHSA-h4g8-5qcx-7ccw ; https://nvd.nist.gov/vuln/detail/CVE-2026-150233 ; https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca5350 ; https://learn.microsoft.com/en-us/dotnet/standard/security/secure-string ; https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.cryptographicoperations.zeromemory ; https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages ; https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files#locking-dependencies ; https://github.com/gitleaks/gitleaks ; https://github.com/google/osv-scanner ; https://owasp.org/Top10/2025/ ; https://owasp.org/www-project-application-security-verification-standard/ ; https://github.com/AvaloniaUI/Avalonia/issues/20230.

## Q1 - Version shape: docs/tooling only or targeted code fixes too?

- Context: a threat model alone does not harden anything; a full audit of every subsystem would exceed one version.
- Options:
  - [x] A. Threat model + checklist, then targeted code fixes driven by findings (secret zeroization, path safety, defaults) plus supply-chain gates.
  - [ ] B. Docs and tooling only (threat model, checklist, gates).
  - [ ] C. Broad audit of every subsystem with unrestricted fixes.
- Recommendation: A.
- Comment/Reason: A delivers actual hardening while the findings list bounds the code changes; C violates the single-scope rule and would collide with the open SSH/agent/proxy project items. Research confirms (keep): closes high-ROI gaps with no UX/CI/upgrade creep.

## Q2 - Secret prompt contract: keep `string` or move to `char[]`?

- Context: `SecretPromptDialog`/`PromptSecretCallback` return `string`; SSH.NET takes `string` (`PasswordAuthenticationMethod`) and constructs `PrivateKeyFile` from a passphrase string.
- Options:
  - [x] A. Keep the `string` contract; zero only owned `byte[]`/`char[]` buffers; document the SSH.NET boundary in the audit report.
  - [ ] B. Change the prompt callback to `char[]` end-to-end.
- Recommendation: A.
- Comment/Reason: B still cannot zero SSH.NET's internal string copies, and it churns the UI + auth adapter for a marginal gain; `SecureString` is deprecated and unsupported on Unix. Revisit if SSH.NET exposes span-based APIs. Research confirms (keep): string cannot be safely zeroed; SecureString discouraged (DE0001); SSH.NET #1840 residual.

## Q3 - Where does the threat model live?

- Context: version folders are execution history; the threat model is reusable across future versions.
- Options:
  - [x] A. Lasting product doc `docs/security/threat-model.md`; checklist findings stay in the version folder.
  - [ ] B. Version folder only.
- Recommendation: A.
- Comment/Reason: future versions and reviewers need the model without digging through `docs/project-prompts`; the version folder keeps the execution evidence. Research confirms (keep).

## Q4 - Where does the dependency audit run?

- Context: `dev.ps1 check` is the everyday fast gate (`lint, build, format, analyze, test`); `dev.ps1 audit` needs restore/network and can fail offline.
- Options:
  - [x] A. Keep `check` unchanged; add a separate `check-security` aggregate (`audit` + optional gitleaks/OSV).
  - [ ] B. Add `audit` to `check`.
- Recommendation: A.
- Comment/Reason: keeps the fast gate offline-friendly while the release checklist runs both; `vuln-audit.yml` already covers scheduled advisory checks. Research confirms (keep) but requires documenting NuGetAudit moderate+ / TreatWarningsAsErrors restore-time overlap vs audit High/Critical gate.

## Q5 - Secret scanning tool

- Context: no secret scanning exists today; the deferred 0.2.11 item named gitleaks.
- Options:
  - [x] A. gitleaks wrapper (skip when not installed) with documented install.
  - [ ] B. truffleHog.
  - [ ] C. detect-secrets.
- Recommendation: A.
- Comment/Reason: single binary, fast, scans working tree and git history, redacts findings in reports; matches the deferred-item intent. Research refines: pin gitleaks v8.30.1, use `git`/`dir --redact`; note security-patches-only maintenance and Betterleaks as future watch (no v2 churn now).

## Q6 - OSV-Scanner in addition to `dotnet list package --vulnerable`?

- Context: NuGet audit covers packages; OSV also covers GitHub Actions pins and other ecosystems.
- Options:
  - [x] A. Optional OSV wrapper (skip when absent) next to the existing NuGet audit.
  - [ ] B. Skip OSV; NuGet audit is enough.
- Recommendation: A.
- Comment/Reason: cheap optional coverage for workflow pins; local-only policy (no CI requirement) stays intact. Research confirms (keep) with verification caveat: confirm OSV-Scanner v2 exact CLI and whether unlocked `.csproj` repos are parsed (avoid silent false negative).

## Q7 - Lock-file mode

- Context: no `packages.lock.json` exists; restore is not locked.
- Options:
  - [x] A. Evaluate `RestorePackagesWithLockFile` in T7: enable only if restore stays green for all projects/RIDs and CI is unaffected; otherwise document the deferral.
  - [ ] B. Leave restore unlocked without evaluation.
- Recommendation: A.
- Comment/Reason: locked restore is a supply-chain win but can churn across multi-target/multi-RID projects; the decision needs measured evidence, not assumption. Research confirms (keep): measure NU1004 RID churn with explicit `RuntimeIdentifiers` on Windows+Linux before adopting/deferring.

## Q8 - Analyzer strictness

- Context: `AnalysisMode=Recommended` with `TreatWarningsAsErrors=true` already gates warnings.
- Options:
  - [x] A. Stay at `Recommended`; triage crypto/dispose rules and add `BannedSymbols` entries only with justification.
  - [ ] B. Switch to `AnalysisMode=All` in this version.
- Recommendation: A.
- Comment/Reason: `All` would flood the build with hundreds of unrelated diagnostics and break the scope rule; incremental promotions belong to the analyzer debt register. Research confirms (keep): pin explicit `.editorconfig` severities + narrow `BannedSymbols.txt` (candidate: `SecureString`, `WiresharkKeyLogFilePath`, `GetEnvironmentVariables()`); do not add stale/overlapping security analyzer packages.

## Q9 - Zeroization test strategy

- Context: buffers are private fields; asserting them requires a seam.
- Options:
  - [x] A. Use existing internal access (`InternalsVisibleTo`) or a minimal internal test hook on the owning type; assert cleared buffers after `Dispose`/failure paths.
  - [ ] B. No automated tests; code review only.
- Recommendation: A.
- Comment/Reason: B cannot prove the zeroization contract; A stays small and does not widen the public API. Research confirms (keep): verify owned buffer erasure only; do not overclaim GC/stack wiping.
