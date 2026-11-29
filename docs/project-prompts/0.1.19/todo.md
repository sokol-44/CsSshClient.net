# 0.1.19 Tasks

## T1 Toolchain inventory + capture wrapper
Status: [x]
Acceptance: `tools/profile.ps1` supports trace/counters/gcdump/dump/all; comments state dump pause caveat and gitignored dated artifacts; installed tools verified (no reinstall).
Verify: script parses clean; `dotnet-trace/counters/gcdump/dump --help` succeed; `tools/.profile/` gitignored.
Commit: `Milestone 0.1.19 - T1 <desc>`

## T2 Capture evidence
Status: [x]
Acceptance: dated `tools/.profile/<run>/` contains `.nettrace`, `.speedscope.json`, counters CSV, `.gcdump`, `.dmp`; command log + SHA256 saved to `docs/prompt/0.1.19/capture-report.md`.
Verify: all files non-empty; gcdump/dump readable via tool report commands.
Commit: `Milestone 0.1.19 - T2 <desc>`

## T3 Analysis + findings
Status: [x]
Acceptance: PerfView CPU/GC view + SpeedScope flamegraph; hot stacks recorded; comparison to ≤4 ms parse / ≤30 ms lock contract; findings (if any) filed as future work, not fixed here.
Verify: `docs/prompt/0.1.19/analysis.md` has evidence excerpts + top stacks.
Commit: `Milestone 0.1.19 - T3 <desc>`

## T4 Docs + gates
Status: [x]
Acceptance: docs/usage.md developer profiling section, docs/references.md tool inventory, docs/README.md index, AGENTS.md + `.serena/memories/*` updated; Debug build + full unit suite + rig green.
Verify: `dotnet build LightSshClient.slnx -c Debug`; `dotnet test LightSshClient.slnx --no-build`; `dotnet run --project tools/RigProbe -c Debug`.
Commit: `Milestone 0.1.19 - T4 <desc>`

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
