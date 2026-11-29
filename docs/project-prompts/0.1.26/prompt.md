# 0.1.26 Plan - refresh SharpFuzz/libFuzzer config + externalize fuzz settings

Source spec: `docs/project-prompts/0.1.26-refresh-the-015-sharpfuzz-libfuzzer.md`.

## Findings
- libFuzzer native: no options file (verified via DeepWiki llvm/llvm-project); only `-seed_inputs=@FILE`, `-flag=value`, positional corpus dir. Wrapper-level JSON config is the only feasible layer.
- SharpFuzz 2.2.0: `Fuzzer.LibFuzzer.Run` has no settings object / dict / corpus params; flags go to external engine via wrapper. Confirmed.
- PS 7.3+ `ConvertFrom-Json -AsHashtable`; JSON comments OK since PS 6; repo precedent `tools/test-groups.json`. Confirmed.
- Config data drift since 0.1.5: fuzz.dict lacks KeepAlive/ConnectTimeout/Answerback/ProxyJump/Compression/JSON-field/terminal-token/agent-token entries; seeds lack post-0.1.5 shapes.

## Tasks
- T1: New fuzz target `sshconfig` (SshConfigParser.Parse) + registry/Program registration.
- T2: Externalize fuzz config into `tools/fuzz-config.json` + `tools/fuzz-targets.json`; refactor fuzz.ps1/fuzz-all.ps1/fuzz-repro.ps1/dev.ps1; CLI > per-target > global > script defaults.
- T3: Refresh `tools/fuzz.dict` + `tools/fuzz-seeds/*` to current shapes (byte-exact).
- T4: Extend Cli/Json/Terminal targets to exercise post-0.1.5 code paths.
- T5: Dev/docs alignment (usage.md, references.md, changelog.md, AGENTS.md, 0.1.26 docs).

## Non-goals / To Do
- Native libFuzzer options file / SharpFuzz settings object -> deferred (wrapper config only).
- Live SSH transport fuzzing -> deferred (needs rig sshd + SSH.NET internals).
- Avalonia/SkiaSharp UI fuzzing -> deferred.
- DiagnosticBundleService zip fuzzing -> deferred.
- Committed crash artifacts + CI fuzz gate -> deferred.
- Migrating profile/bench/analyze tools to JSON config -> out of scope.

## Verification
- `dotnet build LightSshClient.slnx -c Debug` (0 warnings) + `dotnet test LightSshClient.slnx --no-build` (641 green).
- `tools/fuzz-repro.ps1 -Target <each of 5> -InputFile <local seed>`: REPRO-CLEAN.
- Config behavior: JSON edits observable without script edits; typo target fails fast; all-targets run reports enabled targets.
- Terminal gate: 600 s / MaxLen 4096, exit 0, no new invariant violations; OSC/color/search paths reached.

Terse machine-to-machine output only.
