# question-deepwiki-indexing.md

Deeper research file — copy into Gemini AI for web research.

### Question

After creating `github.com/sokol-44/XtermSharp.Net` as a public GitHub repo (MIT, 2 NuGet
packages, .NET 10/8, source-derived from `migueldeicaza/XtermSharp`), we want to use the
DeepWiki MCP (https://mcp.deepwiki.com/mcp) to generate/obtain a documentation wiki for this
repository and have it answer questions like "how does the terminal engine work".

Generate a deep research answer covering:
1. Conditions for DeepWiki to index a public GitHub repository (visibility, topics,
   description, homepage, README quality, docs folder).
2. How to trigger wiki generation / refresh for a new repo via the DeepWiki MCP (state tools:
   `read_wiki_structure`, `read_wiki_contents`, `ask_wiki_question`, `generate_wiki`; private
   mode vs public indexing).
3. What README structure yields the best generated wiki (sections like Overview, Features,
   Architecture, Usage, Development, Compatibility, History/Attribution).
4. How to validate the generated wiki and how to query it for the fork/rewrite (upstream
   lineage, vendored engine).

### Answer

### 1. Conditions for DeepWiki to Index a Public GitHub Repository

DeepWiki indexes public GitHub repositories on demand and exposes them through both the web UI (`[https://deepwiki.com/](https://deepwiki.com/)<owner>/<repo>`) and the unauthenticated MCP server (`[https://mcp.deepwiki.com/mcp](https://mcp.deepwiki.com/mcp)`).

| Repository Factor | Indexing Requirement & Practical Impact on `sokol-44/XtermSharp.Net` |
| --- | --- |
| **Visibility** | **Mandatory (`Public`).** The free DeepWiki web service and `[https://mcp.deepwiki.com/mcp](https://mcp.deepwiki.com/mcp)` only index public GitHub repositories. Private repositories require a paid Devin organization account with GitHub integration. |
| **Repo Type (Standalone vs. Fork)** | Both standalone repos and forks can be indexed when submitted directly by URL (`[https://deepwiki.com/sokol-44/XtermSharp.Net](https://deepwiki.com/sokol-44/XtermSharp.Net)`). Creating `XtermSharp.Net` as a standalone repository (with explicit MIT attribution) avoids GitHub fork-network search suppression and ensures DeepWiki treats your codebase as a primary project rather than a thin diff. |
| **GitHub Description, Topics & Homepage** | **Not hard-gated, but high-value context.** DeepWiki does not block indexing if `topics`, `description`, or `homepage` are empty. However, populating them feeds high-level domain signals into the wiki planner and improves discoverability:<br>

<br>• **Description:** *".NET 8/10 terminal emulator engine and UI bindings derived from migueldeicaza/XtermSharp"*<br>

<br>• **Homepage:** `[https://deepwiki.com/sokol-44/XtermSharp.Net](https://deepwiki.com/sokol-44/XtermSharp.Net)` (or your primary NuGet package page)<br>

<br>• **Topics:** `dotnet`, `csharp`, `terminal-emulator`, `xterm`, `vt100`, `ansi` |
| **README Quality** | **Primary architectural anchor.** DeepWiki clones the default branch and uses `README.md`, solution/project files (`.sln`, `.csproj`), and folder structure to plan the wiki hierarchy and Mermaid diagrams. A structured `README.md` prevents generic or misclassified module summaries. |
| **`docs/` Folder** | **Optional, acts as deterministic grounding.** DeepWiki ingests Markdown files in `docs/` alongside source code. Adding concise design notes (e.g., `docs/architecture.md`, `docs/upstream-lineage.md`) reduces LLM misinterpretation of state machines and vendored code. |
| **`.devin/wiki.json` (Optional Steering)** | Committing a `.devin/wiki.json` file in the repo root overrides default page planning with explicit `repo_notes` and `pages` (up to 30 pages on standard/public tiers, 80 on Enterprise). Note that when present, DeepWiki generates **only** the pages listed in `pages`. |

* **Reference:** [DeepWiki Repository Wikis Documentation](https://docs.devin.ai/work-with-devin/deepwiki)

---

### 2. Triggering Wiki Generation & Refresh via MCP (Public vs. Private Mode)

A critical distinction in Cognition's MCP architecture separates **read-only public access** from **authenticated generation/management**:

| Capability / Tool | Public DeepWiki MCP (`[https://mcp.deepwiki.com/mcp](https://mcp.deepwiki.com/mcp)`) | Authenticated Devin MCP (`[https://mcp.devin.ai/mcp](https://mcp.devin.ai/mcp)`) |
| --- | --- | --- |
| **Authentication** | None required (free) | `Authorization: Bearer <API_KEY>` (Devin account) |
| **Repository Scope** | Public GitHub repos only | Public and private connected repos |
| **`read_wiki_structure`** | **Available** — lists generated wiki topics/pages | **Available** |
| **`read_wiki_contents`** | **Available** — retrieves full Markdown documentation | **Available** |
| **`ask_wiki_question`** | **Available** (legacy alias `ask_question` also works) | **Available** (supports querying up to 10 repos at once) |
| **`list_wiki_repos`** | **Not exposed** | **Available** (legacy alias `list_available_repos`) |
| **`generate_wiki`** | **Not exposed** | **Available** — triggers generation/regeneration and waits for completion |

#### Workflow A: Public Mode (`[https://mcp.deepwiki.com/mcp](https://mcp.deepwiki.com/mcp)`, No Devin Account)

Because `[https://mcp.deepwiki.com/mcp](https://mcp.deepwiki.com/mcp)` does not expose `generate_wiki`, you bootstrap indexing once via the web endpoint and then query via MCP:

1. **Initial Generation:** Open `[https://deepwiki.com/sokol-44/XtermSharp.Net](https://deepwiki.com/sokol-44/XtermSharp.Net)` in a browser. If the repository has not been indexed yet, submit the indexing form (protected by invisible reCAPTCHA v2). Medium-sized C# repositories typically finish indexing in **2–10 minutes**.
2. **Check Indexing Status (No-Auth API):** Poll readiness programmatically before calling MCP tools:
```http
GET https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/XtermSharp.Net

```


The response returns `{"status": "unknown" | "indexing" | "completed"}`.
3. **Automatic Weekly Refresh (Badge Trigger):** DeepWiki does not re-index on every Git push. Adding the official badge generated via the [DeepWiki Badge Maker](https://deepwiki.com/badge-maker) to your `README.md` opts the repository into **automatic weekly refreshes**:
```markdown
[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/sokol-44/XtermSharp.Net)

```



#### Workflow B: Private / Authenticated Mode (`[https://mcp.devin.ai/mcp](https://mcp.devin.ai/mcp)`)

If you connect `sokol-44/XtermSharp.Net` (public or private) inside a Devin workspace and configure `[https://mcp.devin.ai/mcp](https://mcp.devin.ai/mcp)` with your API key, your MCP client can directly call `generate_wiki` to trigger an immediate build or regeneration after major refactors or `.devin/wiki.json` edits.

* **References:** [DeepWiki MCP Docs](https://docs.devin.ai/work-with-devin/deepwiki-mcp) | [Devin MCP Docs (`generate_wiki`)](https://docs.devin.ai/work-with-devin/devin-mcp) | [DeepWiki MCP Registry](https://github.com/mcp/cognitionai/deepwiki) | [Cognition DeepWiki MCP Blog](https://cognition.com/blog/deepwiki-mcp-server)

---

### 3. Optimal README Structure for `XtermSharp.Net`

DeepWiki synthesizes its top-level overview, component dependency graphs, and Mermaid sequence/architecture diagrams directly from the headings and explicit file/namespace references in `README.md`. Use the following structure so the wiki cleanly separates your two NuGet packages, your multi-targeting setup, and the vendored terminal engine:

```markdown
# XtermSharp.Net

[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/sokol-44/XtermSharp.Net)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

## Overview
Concise 2–3 sentence summary explaining that XtermSharp.Net is a modern .NET 8 and .NET 10
port/continuation of `migueldeicaza/XtermSharp`, split into two focused NuGet packages:
- `XtermSharp.Core` (headless VT100/VT220/xterm terminal engine, escape parser, and screen buffer)
- `XtermSharp.<UI/HostPackage>` (rendering/platform integration layer)

## Features
- Full CSI, OSC, DCS, and ESC sequence parsing with UTF-8 / wide-character grid support
- Circular scrollback buffer, alternate screen buffer, and attribute/truecolor cell packing
- Zero-UI headless core suitable for SSH clients, terminal multiplexers, and automated testing
- Multi-targeted for `.NET 8.0` (LTS) and `.NET 10.0` with modern SDK-style projects

## Architecture & Repository Layout
Explicitly map directories and key classes so DeepWiki's Mermaid diagrams wire them accurately:
- `src/XtermSharp.Core/` — Core engine (`Terminal`, `EscapeSequenceParser`, `BufferSet`, `Buffer`, `CircularList`, `CharData`, `InputHandler`)
- `src/XtermSharp.<UI>/` — Platform/UI control bindings and input/clipboard adapters
- `tests/` — Unit and escape-sequence conformance test suites
- `docs/` — Architectural notes and upstream synchronization guide

Explain the data flow in 3–4 lines:
Raw bytes (`ReadOnlySpan<byte>` / `byte[]`) -> `EscapeSequenceParser` (state machine) ->
`InputHandler` / `Terminal` control handlers -> `Buffer` cell grid mutations -> dirty-row redraw notifications.

## Usage
Provide minimal, compilable C# snippets for both NuGet packages:
1. Instantiating `Terminal` from the core package and feeding UTF-8 byte streams (`terminal.Feed(...)`)
2. Subscribing to output/response events (e.g., DSR/DA queries, title changes) and UI control hosting

## Compatibility
| Package | Target Frameworks | Supported Platforms | Terminal Emulation |
| :--- | :--- | :--- | :--- |
| `XtermSharp.Core` | `net8.0`, `net10.0` | Cross-platform (AnyCPU) | VT100, VT220, `xterm-256color`, TrueColor |
| `XtermSharp.<UI>` | `net8.0`, `net10.0` | Target OS / UI framework | Keyboard, mouse tracking, selection |

## Development
- Prerequisites: .NET 10 SDK (includes .NET 8 targeting/runtime support)
- Build: `dotnet build XtermSharp.Net.sln`
- Test: `dotnet test`
- Pack NuGet artifacts: `dotnet pack -c Release`

## History & Attribution
Explicitly document provenance:
- Derived from [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp) (MIT License), originally ported from [`xtermjs/xterm.js`](https://github.com/xtermjs/xterm.js).
- Summarize key changes in `XtermSharp.Net`: SDK-style `.csproj` migration, `.NET 8` / `.NET 10` target frameworks, two-package NuGet split, and API/performance refinements.

```

* **Reference:** [DeepWiki Wiki Generation & Steering Guide](https://docs.devin.ai/work-with-devin/deepwiki)

---

### 4. Validating the Wiki & Querying Fork / Engine Lineage via MCP

#### Step-by-Step Validation Protocol

Once `public_repo_indexing_status` returns `completed`, verify wiki quality through the three `https://mcp.deepwiki.com/mcp` tools:

1. **Inspect Page Hierarchy (`read_wiki_structure`):**
Call `read_wiki_structure(repoName="sokol-44/XtermSharp.Net")`. Confirm that the generated topic tree contains distinct sections for:
* Both NuGet packages (rather than merging them into a single undifferentiated library)
* The escape-sequence parser and terminal buffer internals
* Build/packaging and upstream lineage


2. **Audit Source Citations (`read_wiki_contents`):**
Retrieve the generated pages with `read_wiki_contents(repoName="sokol-44/XtermSharp.Net")`. DeepWiki embeds clickable file and line-number citations alongside claims. Verify that parser state transitions, buffer scrolling logic, and package boundaries match your actual `.cs` files rather than stale `xterm.js` assumptions.
3. **Run the Core Smoke Query (`ask_wiki_question`):**
Test `ask_wiki_question(repoName="sokol-44/XtermSharp.Net", question="How does the terminal engine work?")`. A well-indexed wiki will trace the exact execution path from incoming byte streams through `EscapeSequenceParser` and `InputHandler` into `BufferSet`/`Buffer` and `CircularList`, citing your actual C# types.
4. **Correct Any Gaps with `.devin/wiki.json`:**
If DeepWiki skips an important namespace or conflates the two NuGet packages, commit a `.devin/wiki.json` file with explicit `repo_notes` explaining the two-package split and `pages` defining the exact pages you want generated.

#### High-Precision MCP Queries for the Fork / Rewrite

When querying `ask_wiki_question` on `sokol-44/XtermSharp.Net`, frame questions around concrete architectural boundaries and file paths:

* **Terminal Engine Internals:**
> *"Trace the end-to-end data flow in the terminal engine when raw UTF-8 bytes containing CSI and OSC escape sequences are fed into `Terminal`, naming the exact classes, state machines, and buffer structures mutated."*


* **Two-Package NuGet Boundary:**
> *"Compare the responsibilities, namespaces, and public API surfaces of the two NuGet packages in this solution. Which components are strictly headless in the core engine vs. coupled to the UI/host package?"*


* **Vendored Engine & Upstream Lineage:**
> *"Based on the codebase structure, namespaces, and documentation, which subsystems are derived from `migueldeicaza/XtermSharp` and what structural, packaging, or .NET 8/10 modernization changes were introduced in `XtermSharp.Net`?"*


* **Cross-Repository Comparison (Upstream vs. Fork):**
* With **Public DeepWiki MCP**, ensure `migueldeicaza/XtermSharp` is also indexed on `deepwiki.com`, then call `ask_wiki_question` sequentially against `migueldeicaza/XtermSharp` and `sokol-44/XtermSharp.Net` to compare class layouts.
* With **Authenticated Devin MCP**, pass both repositories in a single `ask_wiki_question` call (which supports up to 10 repositories simultaneously) to generate a direct architectural diff.


* **References:** [DeepWiki MCP Tool Reference](https://docs.devin.ai/work-with-devin/deepwiki-mcp) | [Devin MCP Multi-Repo Q&A Reference](https://docs.devin.ai/work-with-devin/devin-mcp) | [DeepWiki Verification & Hardening Guide](https://howtoharden.com/guides/deepwiki/)

---

When `.devin/wiki.json` is present during indexing, DeepWiki bypasses default cluster-based planning and generates **only** the pages defined in the `pages` array.
Commit this file to `.devin/wiki.json` in the root of `[github.com/sokol-44/XtermSharp.Net](https://github.com/sokol-44/XtermSharp.Net)`. 

```json
{
  "repo_notes": [
    {
      "content": "XtermSharp.Net (github.com/sokol-44/XtermSharp.Net, MIT License) is a modern .NET 8 and .NET 10 terminal emulator solution source-derived from migueldeicaza/XtermSharp (which originally ported xtermjs/xterm.js to C#). Documentation must clearly distinguish the two NuGet packages in this repository: (1) the zero-UI headless core terminal engine package and (2) the UI/platform control integration package.",
      "author": "Maintainer"
    },
    {
      "content": "Prioritize deep, source-cited explanations of the core terminal engine internals—specifically byte-stream ingestion, the VT100/VT220/xterm escape sequence state machine, CSI/OSC/DCS/ESC command dispatch, primary and alternate screen buffers, circular scrollback storage, and cell attribute packing—so MCP queries about how the terminal engine works trace exact C# classes and execution paths.",
      "author": "Maintainer"
    },
    {
      "content": "Explicitly document provenance and modernization deltas relative to upstream migueldeicaza/XtermSharp, including SDK-style project migration, net8.0 and net10.0 multi-targeting, assembly/NuGet package separation, and API or span/memory optimizations.",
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
          "content": "Include an architectural diagram showing how incoming UTF-8 byte streams flow through the core engine into buffer mutations and upward to the UI/host package."
        }
      ]
    },
    {
      "title": "Terminal Engine Internals",
      "purpose": "Explain how the headless terminal engine operates end-to-end, covering Terminal lifecycle, state management, mode flags (DECSET/DECRST), cursor movement, character encoding, and host response callbacks.",
      "parent": "Overview & Solution Architecture",
      "page_notes": [
        {
          "content": "Trace the exact call chain when bytes are fed into Terminal, highlighting synchronization, dirty-row tracking, and terminal query responses (such as DA and DSR)."
        }
      ]
    },
    {
      "title": "Escape Sequence Parser & Input Handling",
      "purpose": "Document the VT100/VT220/xterm escape sequence parser state machine, transition tables, parameter accumulation, and command dispatch handlers for printable text, C0/C1 control codes, ESC, CSI, OSC, and DCS sequences.",
      "parent": "Terminal Engine Internals",
      "page_notes": [
        {
          "content": "Detail EscapeSequenceParser states and how InputHandler (or equivalent command dispatchers) translates parsed sequences into terminal state and buffer operations."
        }
      ]
    },
    {
      "title": "Screen Buffers, Scrollback & Cell Grid",
      "purpose": "Document BufferSet, Buffer, CircularList, BufferLine, and CharData representations, covering primary vs. alternate screen switching, scroll regions, wide/combining Unicode characters, and SGR color/attribute bit-packing.",
      "parent": "Terminal Engine Internals",
      "page_notes": [
        {
          "content": "Explain memory layout of terminal cells, scrollback eviction behavior, and resize/reflow mechanics."
        }
      ]
    },
    {
      "title": "NuGet Packages & Public APIs",
      "purpose": "Compare the two NuGet packages distributed from this repository, defining their assembly boundaries, target frameworks (net8.0 and net10.0), dependency graphs, and intended consumer integration scenarios.",
      "parent": "Overview & Solution Architecture"
    },
    {
      "title": "Core Terminal Engine NuGet Package",
      "purpose": "Document the headless core NuGet package API surface, installation, initialization, feeding output streams, handling keyboard/mouse input encoding, and embedding in SSH clients, multiplexers, or headless test harnesses.",
      "parent": "NuGet Packages & Public APIs"
    },
    {
      "title": "UI & Host Integration NuGet Package",
      "purpose": "Document the second NuGet package responsible for UI rendering, viewport scrolling, selection, clipboard integration, font/glyph measurement, and platform-specific input translation.",
      "parent": "NuGet Packages & Public APIs",
      "page_notes": [
        {
          "content": "Reference the exact second .csproj assembly name and public control types defined in the repository."
        }
      ]
    },
    {
      "title": "Upstream Lineage & .NET 8/10 Modernization",
      "purpose": "Document the MIT attribution and technical lineage from migueldeicaza/XtermSharp and xtermjs/xterm.js, detailing structural refactoring, two-package splitting, net8.0/net10.0 multi-targeting, and behavioral changes.",
      "parent": "Overview & Solution Architecture",
      "page_notes": [
        {
          "content": "Clearly separate preserved upstream engine components from new additions, modernized C# constructs, and breaking API changes introduced in XtermSharp.Net."
        }
      ]
    },
    {
      "title": "Build, Testing & NuGet Packaging",
      "purpose": "Document prerequisites (.NET 10 SDK with .NET 8 targeting), solution build commands, escape-sequence and unit test suites, and deterministic NuGet packing workflows.",
      "parent": null
    }
  ]
}

```

### Schema & Operational Notes

* **Required Top-Level Keys:** Both `repo_notes` (array of `{ "content": string, "author"?: string }`) and `pages` (non-empty array) are required; omitting `pages` or leaving it empty causes DeepWiki to reject the file.
* **Literal Page Whitelist:** DeepWiki generates *only* the pages listed in `pages`—no more, no less. Every `title` must be unique and non-empty, and `parent` must match an existing page `title` verbatim (or `null` for top-level entries).
* **Platform Limits:** Standard/public wikis allow up to **30 pages**, **100 combined notes** (`repo_notes` + all `page_notes`), and **10,000 characters** per note. This configuration uses 9 pages and 8 notes.
* **Customizing the Second Package Title:** Once your second `.csproj` package ID is finalized, replace `UI & Host Integration NuGet Package` (and its `parent` reference in `NuGet Packages & Public APIs` if renamed) with the exact NuGet package name so MCP queries match your published ID verbatim.
* **Applying Updates:** After pushing `.devin/wiki.json` to your default branch, trigger a wiki refresh on `[https://deepwiki.com/sokol-44/XtermSharp.Net](https://deepwiki.com/sokol-44/XtermSharp.Net)` (or via `generate_wiki` if using authenticated Devin MCP) so DeepWiki rebuilds the page tree from the new configuration.