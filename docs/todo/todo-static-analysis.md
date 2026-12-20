# Static analysis debt register (CsSshClient.net)

Tracks deferred analyzer/style/security rule decisions for `CsSshClient.net` (project `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`, version 0.2.11).

| Rule ID | Repo | Scope | Current Severity | Reason Deferred | Exit/Promotion Trigger | Owner/Review Date |
|---|---|---|---|---|---|---|
| category-roslynator (global) | CsSshClient.net | *.cs | warning | Baseline enabled; keep existing RCS deferrals below | Promote/review on next Roslynator bump | 2026-12-20 |
| RCS1140/1141/1142/1181 | CsSshClient.net | global | none | No mass placeholder XML docs (D9-A) | Revisit when doc policy changes | 2026-12-20 |
| RCS1043 | CsSshClient.net | global | none | Avalonia XAML generates other App partial (D10-B) | Keep unless Avalonia/tooling changes | 2026-12-20 |
| RCS1161 | CsSshClient.net | global | none | D10-B deferred pending compatibility/serialization review | Revisit after enum contract review | 2026-12-20 |
| RCS1194 | CsSshClient.net | global | none | D10-B deferred pending intentional public exception API decision | Revisit with API design change | 2026-12-20 |
| CA1001/CA1305/CA1711/CA1806/CA1845/CA1848/CA1859/CA1861/CA1865/CA1869/CA1873/CA2012/CA2254 | CsSshClient.net | global | suggestion | NetAnalyzers Recommended surfaced noisy/style/perf findings during 0.2.11 phased rollout (D1-A/D4-A) | Promote selected rules after targeted fixes | 2026-12-20 |
| MA0001-MA0260 | CsSshClient.net | global | suggestion | Meziantou.Analyzer added in phased mode (D8-A) | Promote selected bug/security/perf rules after review | 2026-12-20 |
| VSTHRD002 | CsSshClient.net | global (Ssh auth callbacks) | suggestion | SSH.NET/auth callback paths use intentional synchronous waits; changing is risky | Review and promote/suppress per-site after audit | 2026-12-20 |
| VSTHRD100/110 | CsSshClient.net | global | warning | P0 async safety (D7-A) | Keep | 2026-12-20 |
| VSTHRD111/other VSTHRD | CsSshClient.net | global | suggestion | Phased rollout / UI noise (D7-A) | Promote selectively after review | 2026-12-20 |
| gitleaks/OSV-Scanner wrappers | CsSshClient.net | tools/dev.ps1 | optional/skip when missing | Local optional tools (D15/D16) | Install locally or add CI in future project | 2026-12-20 |
| ArchUnitNET boundaries | CsSshClient.net | tests | deferred (not added in 0.2.11) | Package/test wiring deferred to keep 0.2.11 low-risk | Add in next quality-gate follow-up | 2026-12-20 |