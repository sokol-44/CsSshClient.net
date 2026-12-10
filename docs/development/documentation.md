# Documentation & comment rules

- Every class, interface, record, enum, method, and non-trivial lambda must have documentation (XML `///` docs for C# members). Add missing docs when touching a file.
- In long blocks, add short comments marking intent - especially `if` / `else` / `catch` / `switch` branches.
- A `catch` block that intentionally swallows or defers errors must carry a comment explaining why.
- Comment the *why* behind design decisions, not the *what* (e.g. why a temp-file move, why a lock scope).
- Name design patterns explicitly where used (e.g. "TOFU", "composition root", "upsert", "producer/consumer").
- Keep project-level docs (`README.md`) current with architecture, technologies, and package versions; update them when dependencies or structure change.
- `docs/` holds all documentation: `docs/usage.md` (human user guide - keep current with UI/shortcut/behavior changes), `docs/README.md` (index), `docs/changelog.md` (version history), `docs/project-prompts/<version>-<slug>.md` + `docs/project-prompts/<version>/` (versioned specs), `docs/make_plan_for_plan.md` (reusable meta-prompt). Gap registers/todo notes are kept outside this repo in workspace `Temporary-todo/CsSshClient.net-todo/`.
- Keep instruction and documentation files short and split by logical topic; prefer several focused files over one long file.


