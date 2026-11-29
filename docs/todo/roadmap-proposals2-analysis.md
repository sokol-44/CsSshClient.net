# Analysis of roadmap-proposals2.md — Feasibility Triage (2026-11-23)

User directive: create `docs/project-prompts/0.1.x-*.md` source specs (0.1.4/0.1.5 prompt
format) ONLY for items feasible in the current development settings
(Windows dev machine, .NET 10 SDK 10.0.404, WSL Ubuntu without dotnet,
no macOS host, no CI, nuget.org reachable). All versions stay 0.1.x.
Numbering continues after the roadmap-proposals.md specs (0.1.6–0.1.11).

## Specs created

| Source spec | roadmap2 items covered | Feasibility basis |
| --- | --- | --- |
| `0.1.12-add-security-hardening.md` | §2 memory/buffer hardening, parser bounds; §2 SAST (Roslyn analyzers local); §3 dependency auditing (`dotnet list package --vulnerable` script) | Zero `CryptographicOperations.ZeroMemory` call sites today (verified grep); analyzers work without CI; nuget.org reachable |
| `0.1.13-add-hotpath-optimization.md` | §5 allocation reduction + Span/Memory; §3 concurrency/deadlock profiling | dotnet-counters/trace 10.0.750501 installed; RigProbe flood/urandom stress scenarios exist |
| `0.1.14-add-visual-regression-tests.md` | §4 headless UI expansion + visual regression (Skia pixel-diff goldens) | Avalonia.Headless.XUnit 12.1.6 + SkiaSharp already in stack; Windows-only goldens |
| `0.1.15-add-crossplatform-publish.md` | §1 FEASIBLE SUBSET: 5-RID cross-publish from Windows, WSL Linux smoke (install SDK as task step), PublishTrimmed research gate | .NET SDK cross-compiles linux/osx RIDs without those hosts; WSL Ubuntu present |
| `0.1.16-add-a11y-diagnostics-bundle.md` | §6 text export (a11y fallback) + Export Diagnostic Bundle; screen-reader peer research-gated | TranslateToString + DebugLog ring + zip = existing stack; Avalonia automation-peer surface uncertain → research first |

## NOT created (infeasible or stale in current settings)

| roadmap2 item | Reason |
| --- | --- |
| §1 AppImage / Flatpak (Flathub) / .deb / .rpm pipelines | Need Linux packaging hosts + CI; none exists. Deferred (noted in 0.1.15 gap notes). |
| §1 macOS Universal binary RUNTIME verification / Homebrew Cask | No Mac host. osx-x64/osx-arm64 cross-BUILD is included in 0.1.15 (build-verified only, labeled); Cask needs macOS + tap repo. |
| §1 NativeAOT | Avalonia 12 + reflection-heavy SSH.NET unsupported; research note only inside 0.1.15, no implementation spec. |
| §2 CodeQL / Microsoft Security DevOps CLI | Require CI pipeline; repo has none (build+tests are the only gates). Deferred note inside 0.1.12; local Roslyn analyzers adopted instead. |
| §3 Dependabot | GitHub CI config out of repo scope; local `tools/audit.ps1` is the gate (0.1.12). |
| §3 Nullability audit ("remove `#nullable disable` from Terminal") | STALE premise: no `#nullable disable` directives exist. The csproj sets `<Nullable>disable</Nullable>` PROJECT-WIDE deliberately to keep vendored XtermSharp pristine; own files opt in with `#nullable enable` (KeyMapper/TerminalBridge/TerminalControl). Flipping it annotates ~50 vendor files — conflicts with the vendor-pristine policy. No spec; policy change would need explicit user decision. |
| §4 "Establish the missing Core.Tests project" | STALE: `tests/LightSshClient.Core.Tests` exists (71 tests). Schema-migration coverage belongs to 0.1.9 spec. |

## Recommended order

0.1.12 (security) → 0.1.13 (hot path) → 0.1.14 (visual tests) →
0.1.16 (a11y/bundle) → 0.1.15 (cross-platform publish; WSL SDK install +
trimming research are the riskiest steps, schedule when bandwidth allows).
Interleaves with the roadmap-proposals.md queue (0.1.6–0.1.11) by number;
each spec is independently shippable at 0.1.x.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.