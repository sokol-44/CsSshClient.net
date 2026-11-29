# 0.1.21 Verification report

Scope: dev tooling only. No UI/behavior change. Source spec:
`docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md`.

## Tool versions

- Roslynator CLI 1.0.1 (`dotnet tool list -g`; resolved from `%USERPROFILE%\.dotnet\tools\roslynator.exe` — not on PATH).
- Roslynator.Analyzers 5.0.1 (root `Directory.Build.props`, `PrivateAssets=all`; nuget.org flat-container index confirmed).
- `dotnet format` 10.0.404-servicing.26529.119+2ab2854867733112c84ac12c4273d7970ac3afdf (SDK-integrated).
- SDK 10.0.404; Windows host; LAN rig sshd 192.168.0.12.

## Commands / results

| Command | Result |
|---|---|
| `dotnet build LightSshClient.slnx -c Debug` | Build succeeded, 0 Warning(s), 0 Error(s) |
| `dotnet test LightSshClient.slnx --no-build` | 640 passed / 0 failed (87 Core, 105 Ssh, 369 Terminal, 79 Desktop) |
| `pwsh -File tools/analyze.ps1 -Mode Triage -Projects 'LightSshClient.Core,LightSshClient.Ssh,LightSshClient.Desktop'` | exit 1 expected; 131 diagnostics (96 RCS, 5 CA, 8 CS); full log in gitignored `tools/.analysis/` |
| `pwsh -File tools/analyze.ps1 -Mode Gate` | CLI exit 1 from hidden vendor diagnostics only; `blocking-diagnostics: 0`; script exit 0 |
| `pwsh -File tools/format-check.ps1` | `exit-code: 0`, `FORMAT CHECK: clean` |
| `dotnet run --project tools/RigProbe/RigProbe.csproj -c Debug` | 39/39 PASS, exit 0 |
| `git diff --name-only -- src/LightSshClient.Terminal/XtermEngine/ stash/` | empty |

## Disposition

- 96 RCS firings on Core/Ssh/Desktop: RCS1069 (1), RCS1235 (1), RCS1238 (2)
  fixed in T4; RCS1074 (1, disabled-by-default, surfaced only when the gate was
  enabled) fixed in T5; 92 deferred with justification in `docs/todo/todo-static-analysis.md`.
- 22 WHITESPACE firings from the initial format check: all in
  `src/LightSshClient.Ssh/SshNetSession.cs`; corrected by hand (indentation +
  duplicated comment); final format check clean. No repo-wide sweep.
- Vendored XtermSharp and `stash/` untouched in every diff.

## Evidence files

- `plan.md`, `todo.md` — plan + task log.
- `analysis-triage.md` — every RCS ID/location and disposition.
- `format-report.md` — exact format command, exit codes, vendor-pristine proof.
- `../../todo-static-analysis.md` — gap register.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
