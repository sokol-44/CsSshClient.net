# 0.1.25 TODO - normalize line endings (LF->CRLF) + pre-commit hook

- [ ] T1: Baseline audit (count affected files; inventory .gitattributes coverage).
- [ ] T2: .gitattributes hardening (XtermEngine -text, fuzz byte-exact, explicit types).
- [ ] T3: Index normalization (`git add --renormalize .`), verify first-party only.
- [ ] T4: Working-tree LF->CRLF conversion in place, preserve uncommitted edits.
- [ ] T5: Pre-commit hook `tools/hooks/*` + `install-hooks` in dev.ps1.
- [ ] T6: Docs (usage.md, references, AGENTS, changelog).
- [ ] T7: Verification (no warnings, build 0, tests green, hook simulation).

Terse machine-to-machine output only.