# 0.1.10 Plan - OSC 8 hyperlinks + URL detection

Source spec: `docs/project-prompts/0.1.10-add-hyperlinks.md`.
Pragmatic: implement OSC 8 engine link state (per-cell link id/uri, RIS clear, caps).
Renderer hit-testing/underline/plain-URL detection deferred (heavy, interaction risks) -> documented gaps.

## Tasks
- T1 OSC 8 handler (engine): open/close, id grouping, URI cap, RIS clear.
- T2 TerminalOptions/Profile LinkHandling (default on).
- T3 Verification.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.