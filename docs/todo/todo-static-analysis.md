# Static-analysis gap register (0.1.21)

Source: `docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md`. Full triage evidence:
`docs/project-prompts/0.1.21/analysis-triage.md` (96 RCS firings on Core/Ssh/Desktop;
4 fixed, 92 deferred with justification).

## Deferred rules (category enabled at warning, rule set to `none`)

| Rule | Firings | Reason | Re-evaluate |
|---|---:|---|---|
| RCS1140 | 14 | Missing `<exception>` tags; documentation only. | Dedicated docs-only increment. |
| RCS1141 | 61 | Missing `<param>` tags; documentation only. 0.1.12 deferred a comparable naming flood. | Dedicated docs-only increment. |
| RCS1142 | 4 | Missing `<typeparam>` tags; documentation only. | Dedicated docs-only increment. |
| RCS1181 | 9 | `//` comments not converted to XML docs; documentation only. | Dedicated docs-only increment. |
| RCS1043 | 1 | `App` is `partial` because Avalonia XAML generates the other part; removing it breaks compilation. | Never — upstream constraint. |
| RCS1161 | 2 | Implicit enum values may be part of persisted/serialized contracts. | Only with an explicit compatibility review. |
| RCS1194 | 1 | Adding standard exception constructors changes the public API surface. | Only with a deliberate API change. |

## Scope exclusions

- `src/LightSshClient.Terminal/XtermEngine/**` — vendored XtermSharp @ 1bed529,
  `severity = none`. Never edit vendor source to satisfy a stylistic rule (0.1.1/0.1.5 policy).
- Other own Terminal files (`Input/KeyMapper.cs`, `Bridge/TerminalBridge.cs`,
  `Bridge/SearchMatchInfo.cs`, `Controls/TerminalControl.cs`) — `silent`: the
  project compiles with `Nullable=disable` / `TreatWarningsAsErrors=false` to
  keep the vendor boundary intact. They ARE included in the `dotnet format` gate.
- `tests/**` and `tools/**` — `silent`: triage scope was Core/Ssh/Desktop first
  (0.1.12 precedent); no unit-suite or dev-tool firings block the build.
- `.roslynatorconfig` is VS/VS Code extension-only; build-time configuration is
  exclusively `.editorconfig`.
- Roslynator CLI does not honour section-scoped `.editorconfig` exclusions the way
  MSBuild does: `-Mode Gate` still lists hidden diagnostics from `XtermEngine/`.
  `tools/analyze.ps1` therefore gates on `warning`/`error` severity lines in the
  file log (matching the build gate), not on the CLI's "diagnostic found" exit 1.

## Non-goals

- No CI integration (all gates are local).
- No Roslynator auto-fix sweep across vendor or test code.
- No `dotnet format --include-generated` (generated sources stay out of scope).

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
