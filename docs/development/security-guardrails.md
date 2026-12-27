# Security guardrails (dev-time)

Local/CI-friendly guardrails for detecting bad security choices during development.

## Command

- `pwsh -NoProfile -File tools/dev.ps1 check-security` - runs security guardrails (report in `tools/.analysis/runs/<stamp>-check-security/`).

## Primary (bad security choices during development)

- **DevSkim** (`devskim analyze -I src ...`) - insecure API/pattern detection (secrets handling mistakes, weak crypto/TLS patterns, unsafe defaults etc.). Reviewed false positives are suppressed inline with `DevSkim: ignore DSxxxx - reason`.
- **Semgrep** (`semgrep scan --config p/csharp --metrics=off src`, override via `SEMGREP_CONFIG`) - SAST rules for C# security issues.
- **Opengrep** (`opengrep scan --config auto --taint-intrafile ...`) - semgrep-compatible open-source SAST engine.

Primary tools fail the command when they report actionable findings (per tool exit code). Missing-tool/config-unavailable cases are reported; semgrep/opengrep warn when no report is produced (e.g. network/config unavailable).

## Secondary (leak / vulnerable packages)

- **dotnet package audit** (`tools/dev.ps1 audit`) - NuGet vulnerable packages (High/Critical fails).
- **gitleaks** (`gitleaks dir . --redact ...`) - secret leak scan; uses `.gitleaks.toml` allowlist for known false positives (test fixtures/docs examples/build artifacts).
- **OSV-Scanner** (`osv-scanner scan source -r .`) - source/package vulnerability scan.

## Notes

- Do not commit secrets. Never commit gitleaks baselines with raw secret values.
- Prefer fixing findings over suppressions; suppressions must include a specific reason.
