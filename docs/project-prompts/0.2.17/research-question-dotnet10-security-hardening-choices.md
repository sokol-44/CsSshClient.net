# Deep Research Question: .NET 10 security-hardening choices for a desktop SSH client (secret zeroization, path confinement, supply-chain gates, analyzer policy)

Execute deep web research before giving answer.

## Context (self-contained)

Project/work item: `CsSshClient.net` version `0.2.17` security-hardening pass. Version docs live in `docs/project-prompts/0.2.17-security-hardening.md`, `docs/project-prompts/0.2.17/plan.md`, `docs/project-prompts/0.2.17/todo.md` and `docs/project-prompts/0.2.17/implementation-questions-choices.md` in repo `https://github.com/sokol-44/CsSshClient.net`.

Product: lightweight PuTTY-inspired SSH desktop client. Stack: .NET 10 (`net10.0`), Avalonia 12, SkiaSharp, terminal engine `XtermSharp.Net` / `XtermSharp.Net.Avalonia` (NuGet; repo `https://github.com/sokol-44/XtermSharp.Net`), SSH transport `SSH.NET 2026.0.1` (`Renci.SshNet`, repo `https://github.com/sshnet/SSH.NET`). Primary dev host is Windows; a Debian Linux rig is used for cross-platform parity checks.

Verified local baseline (2026-12-23, from repo inspection - do not re-derive):

- `Directory.Build.props`: `TreatWarningsAsErrors=true`, `EnableNETAnalyzers=true`, `AnalysisLevel=latest`, `AnalysisMode=Recommended`, `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`; dev analyzers: Roslynator.Analyzers 5.1.0, Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0, Microsoft.VisualStudio.Threading.Analyzers 18.13.4, Meziantou.Analyzer 3.0.359.
- `tools/dev.ps1 audit` wraps `dotnet list package --vulnerable --include-transitive` (FAIL on High/Critical). `dev.ps1 check` runs `lint, build, format, analyze, test` and does NOT run `audit`.
- No `packages.lock.json` in the repo (unlocked restore).
- No gitleaks or OSV-Scanner configuration exists; GitHub workflows are `.github/workflows/ci.yml`, `release.yml`, `vuln-audit.yml`.
- No `CryptographicOperations.ZeroMemory` call site in `src/`.
- Password/passphrase prompts return `string` (immutable) and feed `PasswordAuthenticationMethod(string)` / `PrivateKeyFile`; SSH.NET keeps its own copies.
- Host-key verification is TOFU (`KnownHostsVerifier`), fails closed without a user callback; CLI rejects `StrictHostKeyChecking=no`.
- OSC 52 is gated per profile (`AllowOsc52Write=false` default, `AllowOsc52Read=true` default) with payload caps/validation in `XtermSharp.Net`.
- Diagnostics dump/log/bundle files use owner-only permissions (`0600` files / `0700` dirs on Unix) via `DiagnosticsFileSecurity`.
- About-window links call `Uri.TryCreate(url, UriKind.Absolute)` + `Launcher.LaunchUriAsync` without an explicit scheme allowlist.

Current decision log to validate/expand (see `implementation-questions-choices.md`):

- Q1: full pass = threat model + checklist + targeted code fixes + supply-chain gates.
- Q2: keep the `string` secret-prompt contract; zero only owned `byte[]`/`char[]`; document the SSH.NET boundary.
- Q3: threat model as lasting `docs/security/threat-model.md`.
- Q4: separate `check-security` aggregate instead of adding `audit` to `check`.
- Q5: gitleaks as the secret scanner.
- Q6: optional OSV-Scanner wrapper next to the NuGet audit.
- Q7: evaluate lock-file mode with measured evidence.
- Q8: keep `AnalysisMode=Recommended`; triage crypto/dispose rules; justified `BannedSymbols` entries only.
- Q9: zeroization tested through internals access or a minimal internal test hook.

## Constraints

- No new features or UX changes; hardening only. No SSH agent forwarding, ProxyCommand, forwarding or SSH.NET upgrade/crypto-policy work (separate work items). Keep `SSH.NET 2026.0.1` unless an advisory forces a documented decision.
- Local tooling only; gitleaks/OSVs must skip cleanly when absent. No CI pipeline is required by this version.
- Must stay compatible with Windows (primary) and Debian Linux (rig) on .NET 10.
- No secrets, dumps with sensitive data, or terminal payloads in answers; quote only public code.
- Prefer primary sources (Microsoft Learn, GitHub repos/releases, OWASP, NuGet docs, tool docs). Mark uncertainty explicitly; do not guess undocumented behavior.

## Questions for research

### 1. Secret zeroization in managed .NET 10

- What is the current official guidance for clearing secret material in .NET (byte/char buffers): `CryptographicOperations.ZeroMemory`, `Array.Clear`, pinned arrays, `stackalloc`, `Span<T>`? Which patterns survive JIT/GC optimizations and which are known to be elided or copied by the moving GC?
- Is `SecureString` formally deprecated/unsupported, and what do Microsoft docs recommend instead for passwords held across a synchronous library call?
- Can a `string` secret ever be reliably zeroed? Summarize the evidence and the recommended residual-risk wording for an audit report.
- Which .NET 10 analyzers/rules detect unsafe secret handling (if any), and what do they actually cover?

### 2. SSH.NET 2026.0.1 secret-holding and disposal surface

- Which SSH.NET types hold credentials or key material (`PasswordAuthenticationMethod`, `PrivateKeyFile`, `PrivateKeyAuthenticationMethod`, `SshClient`/`Session`, agent-related types)? Which implement `IDisposable`, and what is the recommended disposal order in a session wrapper?
- Are there known SSH.NET issues about retained plaintext copies, passphrase strings, or undisposed authentication methods? What is the current mitigation status (with issue links)?

### 3. Cross-platform local path confinement (.NET 10)

- What is the recommended, minimal, cross-platform way to prove a derived local path is contained under an allowlisted root: `Path.GetFullPath`, `Path.TrimEndingDirectorySeparator`, `Path.GetRelativePath`, `FileSystemInfo.ResolveLinkTarget`, `File.OpenHandle`? Give the concrete containment predicate (including trailing-separator and case-sensitivity rules per OS).
- What are the real TOCTOU-safe options in .NET (handle-based `FileStream(SafeFileHandle, ...)`, `FileOptions`, `FileShare`), and where is there no `openat`-style primitive?
- Per-OS pitfalls to encode in tests: Windows reparse points/junctions, 8.3 short names, UNC/`\\?\` device paths, alternate data streams, case-insensitivity, reserved device names; Linux symlink loops, case-sensitivity, mount-point crossings.
- Which shape should the delete/overwrite/read guard take (allowlisted root + minimum depth + ownership evidence), and are there maintained libraries worth using instead of hand-rolled checks?

### 4. Externally launched URIs (Avalonia)

- What are the documented semantics of Avalonia `Launcher.LaunchUriAsync` on Windows/Linux/macOS, and which schemes can reach shell handlers?
- What scheme allowlist is recommended (e.g. `https` only, or `https` + `http`) and what normalization/parsing must precede it to avoid `file:`, `ms-msdt:`, `search-ms:`, `javascript:` and similar handler abuse? Provide a minimal C# shape.

### 5. Analyzer security policy for .NET 10

- Which security-relevant CA rules still exist in the .NET 10 SDK analyzers (e.g. `CA5350`, `CA5351`, `CA5358`, `CA5397`, `CA5401`, `CA5402`, `CA2000`, `CA2002`, `CA3000`-series), which are deprecated/removed, and which fire under `AnalysisMode=Recommended`?
- What `.editorconfig` severity set is recommended for a security pass without a warning flood? Which `BannedSymbols.txt` entries are worth adding for a credential-handling app (e.g. `SecureString`, weak crypto, `Random` in security contexts)?
- Are third-party analyzers worth adding for security (Roslynator security rules, Meziantou rules, Microsoft.CodeAnalysis.NetAnalyzers vs SecurityAnalyzers packages)? Give evidence, not marketing.

### 6. Supply-chain gates (.NET 10, NuGet, gitleaks, OSV-Scanner)

- In .NET 10, what is the current status of `dotnet list package --vulnerable` (deprecated in favor of `dotnet package list`?) and how does it interact with restore-time `NuGetAudit` (levels, `NuGetAuditSuppress`)? What is the recommended local gate?
- Lock files: current best practice for `RestorePackagesWithLockFile` / `RestoreLockedMode` in app repos with multi-target/multi-RID projects; what churn should be expected; when is it justified to defer?
- OSV-Scanner v2: exact current CLI for scanning a source directory (lockfiles, `Directory.Packages.props`, GitHub Actions pins), what it parses for NuGet, and how to run it as an optional local wrapper.
- gitleaks: current release/CLI (`gitleaks git` vs `gitleaks dir` vs legacy `detect`), recommended config/baseline/allowlist for a .NET repo (test fixtures, fake keys), `--redact`, pre-commit vs on-demand use, and the current correct remediation procedure when a real secret is found (rotate then purge with `git filter-repo`?).
- What is a clean minimal `check-security` gate composition (tools, arguments, skip policy, report artifacts) that matches this repo's local-only policy?

### 7. Threat-model completeness for a GUI SSH client

- Which threat-modeling methodology and reference checklists fit a desktop SSH client best (STRIDE per boundary, LINDDUN for privacy, OWASP ASVS 5.0, OWASP MASVS, OWASP Top 10 2025, RFC 4251 security considerations, OpenSSH security docs)?
- Which trust boundaries are commonly missed for this class of app (clipboard/OSC 52, hyperlinks/OSC 8, host-key prompts, agent socket, file transfer, diagnostics bundles, local profile/known-hosts storage, font loading, URI launching)? Provide a checklist delta against the boundaries already listed in the version plan.

### 8. Alternate viewpoints and decision impact

- Present the strongest case that managed-code zeroization is security theatre, then the strongest counter-case, and state what the evidence supports for this project.
- Same for lock files (reproducibility/supply-chain win vs maintenance churn) and for adding `audit` to the everyday gate.
- For each of the recorded decisions Q1-Q9, say keep or change, with evidence.

## Desired answer format

- Recommended design (concrete, minimal C# code shape) per theme, with rationale.
- Race-by-race handling matrix for path confinement and TOCTOU; per-OS behavior table.
- Test cases to add (per theme).
- Risks/regressions to watch.
- Additional tools (libraries/programs/NuGet packages) worth adopting, with links.
- An additional general research angle and, if possible, a different point of view presented fairly.
- A decision matrix: `Q1`-`Q9` -> keep/change + one-line evidence.
- Provide links for all answers.

Additional points:

- Explicitly list anything that is genuinely impossible in managed .NET (state "cannot be done; residual risk documented" rather than inventing a technique).
- Flag any recommendation that would violate the constraints above (feature creep, CI requirement, dependency upgrade).
- Prefer the simplest option that passes review over elaborate ceremony.
