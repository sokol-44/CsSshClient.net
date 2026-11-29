# 0.1.21 dotnet format verification

Command (from `tools/format-check.ps1`, repo root):

```
dotnet format LightSshClient.slnx --verify-no-changes --severity warn --include ./src/LightSshClient.Core/ ./src/LightSshClient.Ssh/ ./src/LightSshClient.Desktop/ ./src/LightSshClient.Terminal/Input/KeyMapper.cs ./src/LightSshClient.Terminal/Bridge/TerminalBridge.cs ./src/LightSshClient.Terminal/Bridge/SearchMatchInfo.cs ./src/LightSshClient.Terminal/Controls/TerminalControl.cs --exclude ./src/LightSshClient.Terminal/XtermEngine/ ./stash/ --verbosity minimal
```

- SDK: `10.0.404-servicing.26529.119+2ab2854867733112c84ac12c4273d7970ac3afdf`.
- Initial run: exit 2, 22 `WHITESPACE` diagnostics, all in
  `src/LightSshClient.Ssh/SshNetSession.cs` (badly indented block + duplicated
  comment, pre-existing from 0.1.9).
- Fix: hand-corrected that single block (comments/indentation only, no behavior
  change); no repo-wide fix sweep, no `--include-generated`.
- Final run: `exit-code: 0`, `FORMAT CHECK: clean`.
- `--verify-no-changes` sets `ChangesAreErrors=true` / `SaveFormattedFiles=false`:
  neither run rewrote source files. Full logs in gitignored `tools/.analysis/`.

## Vendor-pristine proof

```
git diff --name-only -- src/LightSshClient.Terminal/XtermEngine/ stash/
(empty)
git status --short
 M docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md   # pre-existing user edits
 M docs/project-prompts/0.1.22-add-dev-commands.md                     # pre-existing user edits
 M src/LightSshClient.Ssh/SshNetSession.cs             # this task's whitespace fix
```

`XtermEngine/` and `stash/` are absent from all diffs: vendored source untouched.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
