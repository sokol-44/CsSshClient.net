# 0.2.37 Plan - C# XML documentation comments completeness

## Source work item

- Workspace project: `docs/projects/20261228-2113-csharp-doc-comments-completeness/`
- Repo spec: `docs/project-prompts/0.2.37-csharp-doc-comments-completeness.md`
- Spec reference (authoritative): https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- Documentation/comments-only pass in `CsSshClient.net` (`src/`, `tests/`, `tools/` C# files).
- No behavior changes, no unrelated refactors/fixes/features.

## Overview

Audit all in-scope C# source files for missing/incomplete XML documentation comments and bring them into compliance with the C# documentation comments spec and repo rule (`docs/development/documentation.md`: every class, interface, record, enum, method, and non-trivial lambda must have documentation).

## Architecture / risk notes

- Comment-only changes should not affect runtime behavior; main risk is incorrect parameter/typeparam names or speculative claims.
- Test files contain many methods; comments must be concise and factual.
- Generated `obj/`/`bin/` files are excluded.
- Keep commits small by area (one commit per `Tx`).

## Phased tasks

- **T1 - Version prompt setup**: create spec/plan/todo; confirm scope/exclusions.
- **T2 - Inventory/audit**: identify files/members missing XML docs; record exclusion rules.
- **T3 - Core/Ssh src docs**: add/fix missing XML docs in `src/CsSshClient.Core` and `src/CsSshClient.Ssh`.
- **T4 - Desktop/App/Tools src docs**: add/fix missing XML docs in `src/CsSshClient.App`, `src/CsSshClient.Desktop`, and `tools/`.
- **T5 - Tests docs**: add/fix missing XML docs in `tests/`.
- **T6 - Verification + docs**: run required checks, fix doc issues found by checks, update `CHANGELOG.md`/docs as needed, record outcomes.

## Verification commands

Run from `CsSshClient.net/`:

```powershell
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx -c Debug --no-build
dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic
pwsh -NoProfile -File tools/dev.ps1 check
```

## Dependencies / handoff

- Depends on workspace project `docs/projects/20261228-2113-csharp-doc-comments-completeness/`.
- `XtermSharp.Net` is out of scope for this version (separate repo/version).
- If doc-rule enforcement (CS1591/Roslynator doc rules) is desired, handle as a separate scoped decision/version.

## Outcome / source references

- Status: complete. Tag `v0.2.37` created on final task commit `b73dc4e`.
- Source: `docs/projects/20261228-2113-csharp-doc-comments-completeness/`
- Spec: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, exit 0).
