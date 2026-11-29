# 0.1.26 TODO - refresh SharpFuzz/libFuzzer config + externalize fuzz settings

- [ ] T1: New fuzz target sshconfig (SshConfigParser.Parse) + Program.cs registration.
- [ ] T2: Externalize fuzz config into tools/fuzz-config.json + tools/fuzz-targets.json; refactor wrappers.
- [ ] T3: Refresh tools/fuzz.dict + tools/fuzz-seeds/* to current shapes (byte-exact).
- [ ] T4: Extend Cli/Json/Terminal targets to exercise post-0.1.5 code paths.
- [ ] T5: Dev/docs alignment (usage.md, references.md, changelog.md, AGENTS.md, 0.1.26 docs).

## Non-goals / To Do
- Native libFuzzer options file / SharpFuzz settings object -> deferred (wrapper config only).
- Live SSH transport fuzzing -> deferred.
- Avalonia/SkiaSharp UI fuzzing -> deferred.
- DiagnosticBundleService zip fuzzing -> deferred.
- Committed crash artifacts + CI fuzz gate -> deferred.
- Migrating profile/bench/analyze tools to JSON config -> out of scope.

## Verification & acceptance criteria
- Build Debug 0 warnings; full suite 641 green.
- fuzz-repro for each of 5 targets: REPRO-CLEAN on local seeds; no committed crash artifacts.
- Config behavior: JSON edits (seconds/max_len) or target disable change campaign without script edits; typo fails fast; fuzz-all + dev.ps1 fuzz report enabled targets only.
- Terminal gate 600 s / MaxLen 4096: exit 0, no new invariant violations; OSC/color/search paths reached.
- Scripts, dev.ps1, docs/usage.md, 0.1.26 docs consistent; no stale "4 targets"/hardcoded arrays.

Terse machine-to-machine output only.
