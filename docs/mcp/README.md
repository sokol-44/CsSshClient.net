# MCP servers

MCP servers/connectors in use by this project and how they are configured.

Source of truth: root `.mcp.json`.

| Server | Transport | Purpose |
| --- | --- | --- |
| `serena` | stdio | Serena memories (`core`, `tech_stack`, `task_completion`, ...). Command: `serena start-mcp-server --context=copilot-cli --project-from-cwd`. |
| `microsoft-learn` | http | Microsoft Learn documentation (search / code sample search / fetch). |
| `context7` | http | Up-to-date library/framework documentation grounding. |
| `deepwiki` | http | DeepWiki repository documentation. |

## How configured

- Project-scoped: `.mcp.json` at the repository root.
- User-scoped overrides: user-level MCP config (e.g. `~/.config/opencode/mcp.json`).
- Servers are advisory context sources; they never gate builds or tests.
