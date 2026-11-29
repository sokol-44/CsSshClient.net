# 0.1.21 dotnet format verification

Command (from `tools/format-check.ps1`, repo root):

```
dotnet format CsSshClient.slnx --verify-no-changes --severity warn --include ./src/CsSshClient.Core/ ./src/CsSshClient.Ssh/ ./src/CsSshClient.Desktop/ ./src/CsSshClient.Terminal/Input/KeyMapper.cs ./src/CsSshClient.Terminal/Bridge/TerminalBridge.cs ./src/CsSshClient.Terminal/Bridge/SearchMatchInfo.cs ./src/CsSshClient.Terminal/Controls/TerminalControl.cs --exclude ./src/CsSshClient.Terminal/XtermEngine/ ./stash/ --verbosity minimal
```

- SDK: `10.0.404-servicing.26529.119+2ab2854867733112c84ac12c4273d7970ac3afdf`.
- Initial run: exit 2, 22 `WHITESPACE` diagnostics, all in
  `src/CsSshClient.Ssh/SshNetSession.cs` (badly indented block + duplicated
  comment, pre-existing from 0.1.9).
- Fix: hand-corrected that single block (comments/indentation only, no behavior
  change); no repo-wide fix sweep, no `--include-generated`.
- Final run: `exit-code: 0`, `FORMAT CHECK: clean`.
- `--verify-no-changes` sets `ChangesAreErrors=true` / `SaveFormattedFiles=false`:
  neither run rewrote source files. Full logs in gitignored `tools/.analysis/`.

## Vendor-pristine proof

```
git diff --name-only -- src/CsSshClient.Terminal/XtermEngine/ stash/
(empty)
git status --short
 M docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md   # pre-existing user edits
 M docs/project-prompts/0.1.22-add-dev-commands.md                     # pre-existing user edits
 M src/CsSshClient.Ssh/SshNetSession.cs             # this task's whitespace fix
```

`XtermEngine/` and `stash/` are absent from all diffs: vendored source untouched.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
