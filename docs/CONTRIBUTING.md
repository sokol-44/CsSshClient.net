# Contributing

## Ground rules

- Follow the architecture boundaries (Core/Ssh/Terminal/Desktop dependency DAG;
  see `docs/project-prompts/0.1.0/00-architecture-and-boundaries.md`).
- Build: `dotnet build CsSshClient.slnx -c Debug` (warnings are errors).
- Tests: `dotnet test CsSshClient.slnx --no-build`.
- No product change ships without unit tests + live-rig validation where applicable.

## Commit convention

`Milestone [version] - T[X] [short comment]`, one commit per task `T[X]` from
`docs/project-prompts/<version>/todo.md`; short comment from the actual change, not from
spec text. Docs-only prep / version tags / wrap-up use e.g.
`docs(0.1.22): ...`.

## Documentation contributions

- Versioned work specs live in `docs/project-prompts/<version>-<slug>.md`.
- Reusable meta-prompt lives at `docs/make_plan_for_plan.md`.
- Gap registers / future work: `../Temporary-todo/CsSshClient.net-todo/`.
- User/usage docs: `docs/usage.md` (user guide incl. CLI + GUI), `docs/changelog.md`.

## Licensing

Double license: content of `docs/project-prompts/` is
licensed **CC BY-NC-SA 4.0**; the rest of the project (source code, user docs,
including `docs/make_plan_for_plan.md`) is
licensed **MIT** (WTFPL option per project decision) — see root `LICENSE`.

