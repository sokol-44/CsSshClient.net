# question-deepwiki-wiki-json-integration.md

Deeper research file - copy into Gemini AI for web research.

### Question

Public repo `github.com/sokol-44/XtermSharp.Net` (MIT, .NET 8/10, two NuGet packages: `XtermSharp.Net` headless engine + `XtermSharp.Net.Avalonia` Avalonia control) is already indexed by DeepWiki:

- `https://deepwiki.com/sokol-44/XtermSharp.Net` is published.
- `https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/XtermSharp.Net` returns `{"status":"completed"}`.
- The repo root contains `.devin/wiki.json` (attached below) that defines 9 pages + `repo_notes` describing the intended architecture/provenance.

Problem observed: `read_wiki_structure` currently returns an upstream-shaped wiki that does NOT match `.devin/wiki.json` (it shows pages like "Core Terminal Engine (XtermSharp)", "macOS Frontend (XtermSharp.Mac)", "MacTerminal App", "GuiCsHost and SimpleTester", "Azure Pipelines Build" — none of which exist in this repo layout). The generated wiki appears to reflect upstream `migueldeicaza/XtermSharp` history/content rather than the current repo structure and the `.devin/wiki.json` manifest.

Generate a deep research answer covering:

1. How DeepWiki uses `.devin/wiki.json` (exact supported schema/fields, limits such as max pages, whether `repo_notes`/`page_notes` are honored, and whether DeepWiki generates only the pages listed when `pages` is present).
2. Why an already-indexed public repo might ignore or partially ignore `.devin/wiki.json` (timing: file added before/after first index; default-branch/SHA requirements; file location/encoding/JSON validity; public vs authenticated Devin-indexed behavior).
3. How to force a refresh/regeneration for a public repo so `.devin/wiki.json` is applied (public DeepWiki web flow, public MCP `https://mcp.deepwiki.com/mcp` capabilities/limits, authenticated Devin MCP `https://mcp.devin.ai/mcp` `generate_wiki`/refresh options if applicable, and any "Refresh" UI behavior).
4. How to verify the regenerated wiki matches `.devin/wiki.json` (MCP checks: `read_wiki_structure`, `read_wiki_contents`, `ask_wiki_question`; what a correct structure should look like for this repo).
5. Best-practice `.devin/wiki.json` guidance for this specific repo shape (two-package .NET library, `src/` + `tests/` + `samples/` + `docs/`, spliced git history from upstream) so the wiki explains the real engine flow (`Terminal.Feed` -> `EscapeSequenceParser` -> `InputHandler` -> `BufferSet`/`Buffer`) and distinguishes `XtermSharp.Net` vs `XtermSharp.Net.Avalonia`.
6. Known limitations / gotchas (stale wiki after push, cached index, private-repo-only controls, page count limits, rename/fork lineage confusion).

### Attached `.devin/wiki.json`

```json
{
  "repo_notes": [
    {
      "content": "XtermSharp.Net (github.com/sokol-44/XtermSharp.Net, MIT License) is a modern .NET 8 and .NET 10 terminal emulator solution source-derived from migueldeicaza/XtermSharp (which originally ported xtermjs/xterm.js to C#). Documentation must clearly distinguish the two NuGet packages published from this repository: (1) XtermSharp.Net, the zero-UI headless core terminal engine, and (2) XtermSharp.Net.Avalonia, the Avalonia UI control and host-integration package.",
      "author": "Maintainer"
    },
    {
      "content": "Prioritize deep, source-cited explanations of the core terminal engine internals - specifically byte-stream ingestion (Terminal.Feed overloads), the VT100/VT220/xterm escape sequence state machine (EscapeSequenceParser plus the internal InputHandlers/ dispatchers), CSI/OSC/DCS/ESC command dispatch, primary and alternate screen buffers (BufferSet/Buffer), circular scrollback storage (Utils/CircularList), cell attribute packing (CharData/CharacterAttribute), and resize reflow (ReflowNarrower/ReflowWider/ReflowStrategy) - so MCP queries about how the terminal engine works trace exact C# classes and execution paths.",
      "author": "Maintainer"
    },
    {
      "content": "Explicitly document provenance and modernization deltas relative to upstream migueldeicaza/XtermSharp: the engine is pinned at upstream commit 1bed529cd20748ef9da43753e8dd553f65fc5582 and imported with its real Git history via git-filter-repo, so upstream commits are preserved. Deliberate local deltas are line-ending normalization in four files, a 'using Rune = System.Rune' alias, added BellEvent and DECSCUSR cursor-style support in Terminal.cs, SDK-style project migration, net8.0/net10.0 multi-targeting, namespace/assembly normalization, the public/internal API boundary with PublicAPI.*.txt tracking, and the two-package split. Attribution details live in LICENSE, NOTICE and CHANGELOG.md.",
      "author": "Maintainer"
    }
  ],
  "pages": [
    {
      "title": "Overview & Solution Architecture",
      "purpose": "Provide a high-level architectural overview of XtermSharp.Net, the repository layout, project dependencies across the two NuGet packages, and end-to-end data flow from raw terminal byte streams to rendered grid updates.",
      "parent": null,
      "page_notes": [
        {
          "content": "Include an architectural diagram showing how incoming UTF-8 byte streams flow through Terminal.Feed into EscapeSequenceParser, the InputHandlers dispatchers, BufferSet/Buffer mutations, and upward to TerminalBridge and TerminalControl in XtermSharp.Net.Avalonia."
        }
      ]
    },
    {
      "title": "Terminal Engine Internals",
      "purpose": "Explain how the headless terminal engine operates end-to-end, covering Terminal lifecycle and construction with TerminalOptions and ITerminalDelegate, state management, mode flags (DECSET/DECRST), cursor movement, character encoding, and host response callbacks.",
      "parent": "Overview & Solution Architecture",
      "page_notes": [
        {
          "content": "Trace the exact call chain when bytes are fed into Terminal, highlighting locking expectations (the engine is not thread-safe), update-range/dirty tracking, and terminal query responses such as DA, DSR, DECRQSS and CSI t window manipulation."
        }
      ]
    },
    {
      "title": "Escape Sequence Parser & Input Handling",
      "purpose": "Document the VT100/VT220/xterm escape sequence parser state machine, transition tables, parameter accumulation and dispatch handlers for printable text, C0/C1 control codes, ESC, CSI, OSC and DCS sequences, including internal InputHandlers extensions such as CSI commands, status reports, DECRQSS and colour/OSC handlers.",
      "parent": "Terminal Engine Internals",
      "page_notes": [
        {
          "content": "Detail EscapeSequenceParser states and how the internal InputHandler translates parsed sequences into terminal state and buffer operations, and note the DoS hardening rules: counts, coordinates and payload sizes are clamped rather than trusted."
        }
      ]
    },
    {
      "title": "Screen Buffers, Scrollback & Cell Grid",
      "purpose": "Document BufferSet, Buffer, Line, LineFragment, CharData and Utils/CircularList representations, covering primary vs. alternate screen switching, scroll regions, wide/combining Unicode characters, SGR attribute and colour packing, scrollback eviction, and the ReflowNarrower/ReflowWider resize strategies.",
      "parent": "Terminal Engine Internals",
      "page_notes": [
        {
          "content": "Explain the memory layout of terminal cells, how BufferLine/Line store attribute runs, how CircularList evicts scrollback, and how reflow rebuilds lines after a resize."
        }
      ]
    },
    {
      "title": "NuGet Packages & Public APIs",
      "purpose": "Compare the two NuGet packages distributed from this repository (XtermSharp.Net and XtermSharp.Net.Avalonia), defining their assembly boundaries, target frameworks (net8.0 and net10.0), dependency graphs, public vs. internal API policy, and intended consumer integration scenarios.",
      "parent": "Overview & Solution Architecture",
      "page_notes": [
        {
          "content": "Explain the visibility boundary: public Terminal, TerminalOptions, ITerminalDelegate, buffer projections, SearchService, SelectionService and the transport contracts; internal EscapeSequenceParser, InputHandler, BufferSet and CircularList, enforced through PublicAPI.Unshipped.txt, InternalAPI.Unshipped.txt and EnablePackageValidation."
        }
      ]
    },
    {
      "title": "Headless Terminal Engine Package",
      "purpose": "Document the XtermSharp.Net package API surface: installation, Terminal initialization with TerminalOptions and ITerminalDelegate, feeding remote output, subscribing to DataEmitted and other events, reading screen/scrollback content via ExportText, search and selection services, and embedding in SSH clients, PTY hosts, multiplexers or headless test harnesses.",
      "parent": "NuGet Packages & Public APIs"
    },
    {
      "title": "XtermSharp.Net.Avalonia UI Control Package",
      "purpose": "Document the XtermSharp.Net.Avalonia package: TerminalControl (Skia ICustomDrawOperation rendering, dirty-flag redraw timer, selection, scrolling, zoom and search requests), TerminalBridge (locked feed, device-response routing, search plumbing, clipboard query responses), KeyMapper (VT/xterm key encoding, DECCKM/DECKPAM, modifiers), bundled fonts, and the ITerminalTransport contract that replaces the former CsSshClient-specific session interface.",
      "parent": "NuGet Packages & Public APIs",
      "page_notes": [
        {
          "content": "Reference the exact project path src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj and its public control types, and state that the control layer must never be referenced by the headless package."
        }
      ]
    },
    {
      "title": "Upstream Lineage & .NET 8/10 Modernization",
      "purpose": "Document the MIT attribution and technical lineage from migueldeicaza/XtermSharp (pinned at commit 1bed529cd20748ef9da43753e8dd553f65fc5582) and xtermjs/xterm.js, detailing the git-filter-repo history splice, structural refactoring, namespace and two-package splitting, net8.0/net10.0 multi-targeting, and behavioural changes.",
      "parent": "Overview & Solution Architecture",
      "page_notes": [
        {
          "content": "Clearly separate preserved upstream engine components from import-time edits (line endings, Rune alias, BellEvent, DECSCUSR cursor style), later hardening fixes, modernized C# constructs, and breaking API changes introduced in XtermSharp.Net. Cite NOTICE and CHANGELOG.md."
        }
      ]
    },
    {
      "title": "Build, Testing & NuGet Packaging",
      "purpose": "Document prerequisites (.NET 10 SDK with .NET 8 targeting), the XtermSharp.Net.slnx solution layout, central package management, deterministic and warnings-as-errors builds, MinVer tag-driven versioning, the conformance/vttest/fuzz-regression test suites including the xterm.js fixtures, headless Skia pixel tests, and the dotnet pack / Trusted Publishing release workflow.",
      "parent": null
    }
  ]
}
```
