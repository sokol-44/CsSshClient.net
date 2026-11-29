# Git Commit Rules

- Template: `Milestone [version] - T[X] [short comment]`.
  - `[version]` = version currently under development (e.g. `0.1.18`), matching
    `Directory.Build.props` / the active `docs/project-prompts/<version>/` plan.
  - `T[X]` = the task identifier from that version's `docs/project-prompts/<version>/todo.md`
    (T1, T2, … Tn).
  - `[short comment]` = generated from a short description of the actual changes
    (the work performed / diff). Do NOT copy or derive it from `docs/project-prompts`
    text (spec, plan, or `todo.md` wording); `docs/project-prompts/<version>/todo.md`
    is used only to obtain the `T[X]` identifier.
- One commit per `Tx` step in `todo.md`: commit each completed task individually.
  Do not batch several tasks into one commit, and do not split one task across
  several commits without an explicit user directive.
- Commit immediately when a `Tx` finishes: staging its changes and creating its
  commit is part of completing the task. Do not leave finished `Tx` work
  uncommitted and do not wait for a separate user request to commit. Only an
  explicit user directive may defer or batch the commit (e.g. the 0.1.27 wrap-up).
- Non-task commits (docs-only prep, version tags, wrap-up) keep the same style,
  e.g. `docs(0.1.18): ...` or `Milestone 0.1.18 - T4 tag v0.1.18 final state`.
