# Git Commit Rules

- Template: `Milestone [version] - T[X] [short comment]`.
  - `[version]` = version currently under development (e.g. `0.1.18`), matching
    `Directory.Build.props` / the active `docs/prompt/<version>/` plan.
  - `T[X]` = the task identifier from that version's `docs/prompt/<version>/todo.md`
    (T1, T2, … Tn).
  - `[short comment]` = generated from a short description of the actual changes
    (the work performed / diff). Do NOT copy or derive it from `docs/prompt`
    text (spec, plan, or `todo.md` wording); `docs/prompt/<version>/todo.md`
    is used only to obtain the `T[X]` identifier.
- One commit per `Tx` step in `todo.md`: commit each completed task individually.
  Do not batch several tasks into one commit, and do not split one task across
  several commits without an explicit user directive.
- Non-task commits (docs-only prep, version tags, wrap-up) keep the same style,
  e.g. `docs(0.1.18): ...` or `Milestone 0.1.18 - T4 tag v0.1.18 final state`.
