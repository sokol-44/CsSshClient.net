# 0.1.25 TODO - normalize line endings (LF->CRLF) + pre-commit hook

- [x] T1: Baseline audit (107 tracked files with bare LF; `.gitattributes` lacked vendor/byte-exact exclusions).
- [x] T2: .gitattributes hardening (XtermEngine -text, fuzz byte-exact, XtermEscapeSequences, binary types, explicit eol overrides).
- [x] T3: Index normalization (`git add --renormalize .`) - index already LF; only `.gitattributes` blob changed.
- [x] T4: Working-tree LF->CRLF conversion for 107 first-party files (no content edits lost; working tree clean).
- [x] T5: Pre-commit hook `tools/hooks/*` + `install-hooks` in dev.ps1 (LF shell shim excluded).
- [x] T6: Docs (usage.md, AGENTS.md, changelog.md; plan/prompt/todo committed).
- [x] T7: Verification (no warnings, build 0 warnings, 641/642 tests pass, hook simulation passes).

Known pre-existing failure (unrelated to 0.1.25): `Putty083_SilentServer_TimesOutBounded` times out at ~15 s instead of the asserted <15 s; reproduced on clean HEAD before any changes. All other 641 tests pass.

Terse machine-to-machine output only.