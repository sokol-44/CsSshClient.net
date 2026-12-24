# 0.2.17 Advisory triage (T8)

Date: 2026-12-24
Command: `pwsh -NoProfile -File tools/dev.ps1 audit`
Result: PASS / clean (exit 0). No High/Critical advisories reported by `dotnet list package --vulnerable --include-transitive`.

Projects checked: CsSshClient.Core, CsSshClient.Desktop, CsSshClient.Ssh, CsSshClient.Core.Tests, CsSshClient.Desktop.Tests, CsSshClient.Ssh.Tests.
Source: https://api.nuget.org/v3/index.json

| Package / component | Finding | Reachability | Decision | Review date |
|---|---|---|---|---|
| NuGet dependencies (all projects) | No High/Critical advisories reported | n/a | No action | Next release / next audit run |
| SSH.NET 2026.0.1 | CVE-2026-150233 / GHSA-h4g8-5qcx-7ccw (SCP traversal) affects `< 2026.0.1`, fixed in 2026.0.1 | n/a (already on fixed version) | No upgrade forced; keep pinned 2026.0.1 | Re-check on next SSH.NET release |
| SSH.NET 2026.0.1 | #1840 plaintext password copies in managed memory (open, no fix indicated) | runtime auth path | Residual risk documented (cannot zero SSH.NET internals); no package change | Re-check on next SSH.NET release |
| SSH.NET 2026.0.1 | #1851 ShellStream.Dispose deadlock (open) | close/dispose path | Mitigated by existing teardown order (client before stream, no pre-Disconnect); add/keep regression coverage | Re-check on next SSH.NET release |

## Policy note (F-004)

- Restore/build gate (`Directory.Build.props`): `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=moderate`, `TreatWarningsAsErrors=true` - moderate+ vulnerable packages fail restore/build.
- `tools/dev.ps1 audit` / `tools/dev-lib/audit.ps1`: reports `dotnet list package --vulnerable --include-transitive` and fails on High/Critical (exit 2 via wrapper) for explicit triage/reporting.
- Intent: build/restore is stricter (blocks moderate+); audit report command highlights High/Critical for response/triage. No silent downgrade. Future change: align thresholds only with explicit decision.
