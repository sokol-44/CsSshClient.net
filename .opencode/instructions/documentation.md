# Documentation & Comment Rules (apply to every code change)

- Every class, interface, record, enum, method, and non-trivial lambda must have documentation (XML `///` docs for C# members). Add missing docs when touching a file.
- In long blocks, add short comments marking intent — especially `if` / `else` / `catch` / `switch` branches.
- A `catch` block that intentionally swallows or defers errors must carry a comment explaining why.
- Comment the *why* behind design decisions, not the *what* (e.g. why a temp-file move, why a lock scope).
- Name design patterns explicitly where used (e.g. "TOFU", "composition root", "upsert", "producer/consumer").
- Keep project-level docs (`README.md`) current with architecture, technologies, and package versions; update them when dependencies or structure change.
- `docs/` holds all documentation: `docs/usage.md` (human user guide — keep current with UI/shortcut/behavior changes; CLI + GUI reference merged here), `docs/README.md` (index), `docs/changelog.md` (version history), `docs/project-prompts/<version>-<slug>.md` + `docs/project-prompts/<version>/` (versioned specs), `docs/make_plan_for_plan.md` (reusable meta-prompt), `docs/todo/` (gap registers / future work).
- Keep instruction and documentation files short and split by logical topic; prefer several focused files over one long file.
- **Always update project memory with all findings**: after any discovery (environment quirk, API behavior, test-server change, tooling result), persist it to Serena memories (`core`, `tech_stack`, `task_completion`, or a dedicated memory) and the relevant repo docs in the same work session — never leave findings only in the conversation.
