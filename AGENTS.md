# C#sshClient.net

Lightweight PuTTY-inspired SSH client. .NET 10 (`net10.0`), Avalonia 12, SkiaSharp, XtermSharp.Net (NuGet), SSH.NET.

## Rules
- If anything is doubtful or contradictory, stop and ask - do not guess or hallucinate.
- Keep changes consistent with existing project structure and conventions.

## Commit / tag discipline (when executing version tasks)
- Commits: follow [`docs/development/git-workflow.md`](docs/development/git-workflow.md) - template `Milestone [version] - T[X] [short comment]`, one commit per `Tx` step in `todo.md` (`[version]` = version under development, `[X]` = task number, `[short comment]` = generated from a short description of the actual changes, not from `docs/project-prompts` text). Commit immediately when each `Tx` finishes; defer/batch only on an explicit user directive.
- ALWAYS create the release tag at the end of a version's work: once the last `Tx` is committed and final verification is green, tag that last task commit with a lightweight `v<Version>` tag. Tagging is part of completing the version - never leave a finished version untagged without an explicit user directive.

## Current state (verified)
- `0.2.34` is the current version (`Directory.Build.props`); tag the last task commit as `v0.2.34` after green verification (per version workflow).
- Terminal engine/control is external: NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia` (`[0.2.19]`). No in-repo `CsSshClient.Terminal` project; Desktop bridges `ISshSession -> ITerminalTransport` via `SshTerminalTransportAdapter`.

## Quick check
- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx --no-build`

## Dev docs
- `docs/development/build-and-test.md` — commands, toolchain pins, test quirks.
- `docs/development/architecture.md` — project boundaries, scope exclusions, spec index.
- `docs/development/threading.md` — SSH/terminal/UI thread contract.
- `docs/development/documentation.md` — docs/comment rules.
- `docs/development/git-workflow.md` — commit/tag convention.
- `docs/development/dev-commands.md` — `tools/dev.ps1` / `just` command reference.
- `docs/development/refactoring-guardrails.md` — safe refactor rules and report-first guardrails.
- `docs/development/security-guardrails.md` — dev-time bad-security-choice guardrails (DevSkim/semgrep/opengrep primary; audit/gitleaks/osv secondary).
- `docs/references.md` — external references & dependencies.






