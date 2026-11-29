# 0.1.25 Plan - normalize line endings (LF->CRLF) + pre-commit hook

Source spec: user request 2026-11-26 via make_plan_for_plan. Eliminate "LF will be replaced by CRLF the next time Git touches it" warnings. .gitattributes already declares `* text=auto eol=crlf` but index/working tree not renormalized. Approach chosen: git add --renormalize + first-party-only scope + tools/hooks/pre-commit installed via dev.ps1.

## Findings
- .gitattributes present with `* text=auto eol=crlf`; fuzz-seeds excluded; binaries listed.
- Vendored XtermEngine not explicitly excluded (add `-text`).
- Working tree shows warnings on modified files (AGENTS.md, changelog.md, todo.md, Terminal.cs, FuzzCrashRegressionTests.cs).
- No pre-commit hook exists (.git/hooks/pre-commit absent); no tools/hooks dir.
- dev.ps1 is the unified command surface (0.1.22); extend with install-hooks.

## Tasks
- T1 Baseline audit: count affected files, inventory .gitattributes coverage.
- T2 .gitattributes hardening (vendor + fuzz byte-exact + explicit types).
- T3 Index normalization via `git add --renormalize .` (first-party only).
- T4 Working-tree LF->CRLF conversion in place, preserving uncommitted edits.
- T5 Pre-commit hook + install step in dev.ps1.
- T6 Docs (usage.md, references, AGENTS, changelog).
- T7 Verification (no warnings, build 0, tests green, hook simulation).

## Non-goals / To Do
- Cross-platform hook without pwsh deferred.
- Historical blob rewrite deferred (destructive).
- Binary/fuzz byte-exact inputs excluded by design.

Terse machine-to-machine output only.