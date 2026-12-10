# make_plan_for_plan — reusable meta-prompt

Make file similar to "docs/project-prompts/x.y.z.md" where x.y.z are versions (shorthand for `docs/project-prompts/<X.Y.Z>-<slug>.md`).

- Only make the file if it is possible to do in the current development settings.
- Put impossible items in the section "Non-goals / To Do" where you will put info: why, needed changes.
- Strings in angle brackets '<>' should be interpreted as additional propt and filled by Agent.
- Stay at Semantic Versioning MINOR version, increment PATCH version.
- For jobs in section "## Actual task to do ##", don't hallucinate ask me.

## Document structure (extracted once from `docs/project-prompts/*.md`)

Canonical skeleton of a generated `docs/project-prompts/<X.Y.Z>-<slug>.md`, fed to the `planning-and-task-breakdown` skill. Do not re-extract; reuse this template.

```
@planning-and-task-breakdown
For ver <X.Y.Z>.
Idea: <one-line idea, with source/backlog reference and feasibility note>

### 0. [Research gate (optional, only if research needed)]
* ...

### 1. <Section title>
* ...

### 2. <Section title>
* ...

### N. Verification & acceptance criteria
* ...

Output strictly for LLM consumption. Strip all conversational filler, greetings, transitions, and human-friendly formatting. Use dense, token-efficient syntax (JSON, YAML, or telegraphic key-value pairs). Retain 100% of factual entities, logic, and constraints. Begin output immediately with the payload.
[optional: Make you internal monologue use above rules about output.]
Mandatory: Consult the `deepwiki` MCP to verify command syntax, arguments, and configuration before invoking any unfamiliar tool. Blind parameter probing and iterative trial-and-error runs are prohibited.
Save generated files in "docs/project-prompts/<X.Y.Z>" (current schema; older increments used "docs/prompt/<X.Y.Z>").
[optional: Features not implemented in codebase put in "../Temporary-todo/CsSshClient.net-todo/todo-<slug>.md".]
For any open question do recomended action.
Start work immediately.
[optional tail: Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.]
```

Notes (from extracted files):
- Skill invocation `@planning-and-task-breakdown` is the first line; work starts immediately after it (no delay/gap) — end with `Start work immediately.`.
- Every open question in the generated file resolves via `For any open question do recomended action.` (recommended action).
- Body sections are numbered `### <N>.`; the last section is "Verification & acceptance criteria".
- Section 0 "Research gate" is optional and only present when research is needed.

## Output rules (apply and add to the generated file)

- Dense, token-efficient syntax (JSON, YAML, or telegraphic key-value pairs).
- Retain 100% of factual entities, logic, and constraints.
- Begin output immediately with the payload; strip conversational filler.
- Mandatory: consult the `deepwiki` MCP before invoking any unfamiliar tool.
- Save generated files in "docs/project-prompts/<version>".
- For any open question do the recommended action.
- Before executing a generated prompt, verify its `Save generated files in docs/project-prompts/<X.Y.Z>` tail names its own version; generated artifacts (`prompt.md` + `todo.md` + task reports such as `fuzz-report.md`) go in that version's dir, never a different version's (0.1.27 prompt initially pointed at 0.1.26). Older 0.1.19–0.1.21 sets used `plan.md`.

## Actual task to do ##

## Addendum 0.1.31 — Linux toolchain + fuzz engine (2026-11-30)

- Accepted fix for pwshdotnet@192.168.0.12 `just fuzz` failure (Linux host):
  platform-select libFuzzer engine binary. Linux -> `libfuzzer-dotnet-debian`
  (pinned release v2025.05.02.0904; sibling asset `libfuzzer-dotnet-ubuntu` also published);
  Windows -> `libfuzzer-dotnet-windows.exe`. Root cause: Windows PE executed on Linux ->
  engine launch failure in tools/dev-lib/fuzz-campaign.ps1 (run step); exit 1 ->
  FINDINGS report emitted by tools/dev-lib/fuzz.ps1. fuzz-repro -All unaffected
  (no engine; direct driver + SharpFuzz replay).
- Toolchain platform audit: managed `dotnet tool install -g` family (ilspycmd, Roslynator.DotNet.Cli,
  dotnet-dump/gcdump/counters/trace, SharpFuzz.CommandLine, PSScriptAnalyzer, BenchmarkDotNet) is
  cross-platform; no separate Linux-native builds required.
- PerfView 4.0.2: Windows-only (release assets: PerfView.exe + nupkg/pdb/source; no Linux binary)
  -> cannot run natively on Linux; wine fallback only when available.
- Wine availability: scripts must check dynamically via `wine --version`. Linux host provides
  wine-10.0 (Debian 10.0~repack-6). Use wine only as fallback for Windows-only binaries when the
  dynamic availability check passes; otherwise emit a clear unsupported-on-Linux notice.
