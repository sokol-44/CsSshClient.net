# Analysis of roadmap-proposals3.md — Feasibility Triage (2026-11-24)

User directive: create `docs/project-prompts/0.1.x-*.md` source specs (0.1.4/0.1.5 prompt
format) ONLY for tools feasible in the current development settings, then
record install instructions for the new tools. All versions stay 0.1.x.
Numbering continues after 0.1.18 (in-progress fuzz fix release;
`Directory.Build.props Version=0.1.18`) → 0.1.19–0.1.21.

## Environment facts verified this session

- Windows host; SDK 10.0.404 (`dotnet --version`); no CI — build + tests are the only gates.
- nuget.org reachable (HTTP 200); npm registry reachable via Bun 1.4.5 (`bun pm view speedscope version` → 1.25.0).
- Installed global tools: `dotnet-counters`, `dotnet-dump`, `dotnet-trace` (all 10.0.750501), `dotnet-outdated-tool` 4.9.0, `ilspycmd` 11.2.0.10050, `sharpfuzz.commandline` 2.2.0. `dotnet-gcdump` 10.0.750501 installed 2026-11-24 (was absent at analysis time). `roslynator.dotnet.cli` 1.0.1 installed 2026-11-24 (command: `roslynator`).
- Bun 1.4.5 + bunx present (`D:\Users\msokolowski\.bun\bin`, on PATH) — global user directive: use bun/bunx for all JS/TS commands, never npm/npx. Node/npm also present (nvm path) but not to be used. winget present (`Microsoft.PerfView` 4.0.2 available); VS Code present. PerfView is NOT a NuGet global tool (`dotnet tool search perfview` returns unrelated packages) — ZIP/winget only.
- `dotnet format` built into SDK 10.0.404. RigProbe flood/urandom/big-transfer scenarios + `tools/audit.ps1` exist as stress/gate infrastructure.

## Specs created

| roadmap3 tool | Spec | Feasibility basis |
| --- | --- | --- |
| PerfView + SpeedScope + dotnet-gcdump / dotnet-dump | `0.1.19-add-profiling-toolchain.md` | PerfView 4.0.2 via winget/GitHub ZIP on Windows host; `dotnet-trace` 10.0.750501 artifacts already produced by RigProbe; SpeedScope 1.25.0 via bun (or web viewer); gcdump installable, dump already installed. Local profiling only. |
| BenchmarkDotNet | `0.1.20-add-benchmarking.md` | Stable 0.15.8 from nuget.org; standalone `tools/Benchmarks` project kept out of `LightSshClient.slnx`; Release-only on Windows. |
| Roslynator + `dotnet format` | `0.1.21-add-static-analysis-and-formatting.md` | `Roslynator.DotNet.Cli` 1.0.1 (verified global tool) + `Roslynator.Analyzers` 5.0.1 (NuGet); `dotnet format` in SDK; run locally, no CI. Triage-before-enable handles `TreatWarningsAsErrors=true`; vendor XtermEngine excluded. |

## NOT created as separate specs (deferred / constrained inside specs)

| roadmap3 item | Reason |
| --- | --- |
| SpeedScope as a repo-hosted/web service | Viewer only, no product code; `bun add -g speedscope` or https://www.speedscope.app covered inside 0.1.19. |
| `dotnet-dump` in automated test gates | Pauses the target process briefly — local stress/manual lock inspection only (0.1.19 caveat). |
| Roslynator/DotNetFormat auto-fix across vendored `XtermEngine/` | Vendor-pristine policy (`Nullable=disable`, `TreatWarningsAsErrors=false`, `NoWarn` in Terminal csproj) — scope/exclude inside 0.1.21, never a repo-wide sweep. |
| Any 0.2.x version bump | User directive: stay 0.1.x. |

## Installing the new tools/libraries

Run from PowerShell in the repo root (all confirmed reachable/installable this session):

```powershell
# 1. PerfView 4.0.2 — NOT a dotnet global tool (winget or GitHub release ZIP).
winget install --id Microsoft.PerfView --exact
#    alternative: https://github.com/microsoft/perfview/releases/latest → PerfView ZIP → extract outside repo

# 2. dotnet-gcdump — match installed 10.0.750501 diagnostic tools.
dotnet tool install -g dotnet-gcdump --version 10.0.750501
#    dotnet-dump 10.0.750501 is ALREADY installed; do not reinstall.

# 3. SpeedScope 1.25.0 — optional (web viewer at https://www.speedscope.app works too).
bun add -g speedscope          # bun/bunx only; do not use npm/npx (global directive)

# 4. Roslynator — verified global CLI + analyzer NuGet package.
dotnet tool install -g Roslynator.DotNet.Cli --version 1.0.1
dotnet add package Roslynator.Analyzers --version 5.0.1   # in the target project(s), triage firings first

# 5. BenchmarkDotNet 0.15.8 — PART OF 0.1.20, NOT a global setup step.
#    The project does not exist yet; SKIP this until 0.1.20 is started.
#    When starting 0.1.20, scaffold first, then add the pinned package:
dotnet new console -n LightSshClient.Benchmarks -o tools/Benchmarks -f net10.0
dotnet add tools/Benchmarks/LightSshClient.Benchmarks.csproj package BenchmarkDotNet --version 0.15.8
#    Keep --version 0.15.8: unpinned 'dotnet add package' can pull 0.16.0-preview.2.

# 6. dotnet format — no install (built into SDK 10.0.404).
dotnet format --verify-no-changes
```

Post-install verify: `dotnet tool list -g` (expect gcdump + Roslynator.Cli added),
`roslynator --version`, `speedscope --version`, `bun --version` / `bunx --version`,
`PerfView.exe /?`, `dotnet format --version`. Keep all captures/artifacts in gitignored
`tools/.profile/`; never commit generated trace/dump files.

### Post-install verification (user-run, 2026-11-24) — ALL PASS

| Check | Observed |
| --- | --- |
| `dotnet tool list -g` | counters/dump/gcdump 10.0.750501, outdated 4.9.0, trace 10.0.750501, ilspycmd 11.2.0.10050, roslynator.dotnet.cli 1.0.1 (`roslynator`), sharpfuzz 2.2.0 |
| `roslynator --version` | `1.0.1.0` |
| `speedscope --version` | `v1.25.0` (installed via `bun add -g speedscope`) |
| `bun --version` / `bunx --version` | `1.4.5` / `1.4.5` |
| `dotnet format --version` | `10.0.404-servicing.26529.119+2ab2854867733112c84ac12c4273d7970ac3afdf` (SDK-integrated; build string is expected) |
| `PerfView.exe /?` | Opens help window successfully |

BenchmarkDotNet remains uninstalled by design (0.1.20 prerequisite, see step 5).

## Recommended order

0.1.19 (profiling toolchain) → 0.1.20 (benchmarking) → 0.1.21 (static analysis
+ formatting). 0.1.19 produces evidence that may feed 0.1.13-style follow-ups;
0.1.20/0.1.21 are independent, tooling-only increments with no product-code or
test-gate changes. Each spec is independently shippable at 0.1.x.
Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
