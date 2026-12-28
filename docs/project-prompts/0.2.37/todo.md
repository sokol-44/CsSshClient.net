# 0.2.37 TODO - C# XML documentation comments completeness

## Scope (mandatory)

- **Source work item**: `docs/projects/20261228-2113-csharp-doc-comments-completeness/` (workspace project)
- **Rule**: this source work item is the only scope of this version (no unrelated fixes/features).
- Docs/comments-only pass. No behavior changes.

## Tasks

- [x] T1 - Version prompt setup + version bump: add `docs/project-prompts/0.2.37-csharp-doc-comments-completeness.md` and `docs/project-prompts/0.2.37/{plan.md,todo.md}`; bump `Directory.Build.props` version to `0.2.37`; add changelog entry.
- [x] T2 - Audit inventory + `src/CsSshClient.Core`: inventory missing/incorrect XML docs; fix Core C# files.
- [x] T3 - `src/CsSshClient.Ssh`: add/fix missing XML docs.
- [x] T4 - `src/CsSshClient.App` + `src/CsSshClient.Desktop`: add/fix missing XML docs.
- [x] T5 - `tools/`: add/fix missing XML docs.
- [x] T6 - `tests/`: add/fix missing XML docs.
- [x] T7 - Verification + docs: run build/test/format/check, fix issues, update repo docs (`README.md`, `AGENTS.md`, `CHANGELOG.md`, `.devin/wiki.json`, `docs/*` as needed), record outcomes, tag `v0.2.37`.

## Verification

- [x] `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors)
- [x] `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed / 4 skipped Unix-only; 0 failed)
- [x] `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS (0 of 166 files formatted)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, exit 0; lint/build/format/analyze/quality-report/test/check-skipped-tests=0)

## Notes

- Spec: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments
- Exclude generated `bin/`/`obj/` artifacts.
- User-requested scope addition (same version): enabled CS1591/Roslynator doc rules (RCS1138-RCS1142) as build/analyzer gates (`GenerateDocumentationFile=true`, `.editorconfig` severities).
- No README/.devin/wiki content changes required for this docs-only/gate pass.