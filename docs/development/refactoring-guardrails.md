# Refactoring guardrails

Use this for behavior-preserving refactor slices (CS-05/CS-06 baseline).

## Rules

- One scope/slice per version (or explicitly approved combined scope). No unrelated fixes/features.
- Characterization tests before risky refactor; keep tests green after every step.
- Keep public behavior/CLI/SSH semantics unchanged unless the version scope explicitly says otherwise.
- Prefer small extractions and clear names over big rewrites.

## Local checks

- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- `dotnet format CsSshClient.slnx --verify-no-changes`
- `pwsh -NoProfile -File tools/dev.ps1 check`
- Report-only hotspot/duplication scan: `pwsh -NoProfile -File tools/dev.ps1 quality-report`

## Automated guardrails

- `tests/CsSshClient.Core.Tests/Architecture/ArchitectureBoundaryTests.cs` prevents Core from referencing Desktop/Ssh/UI/SSH.NET assemblies or exposing those namespaces in public API.
- Add more architecture tests only when boundaries are clear and stable.
