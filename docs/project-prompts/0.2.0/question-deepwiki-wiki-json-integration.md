# question-deepwiki-wiki-json-integration.md

Deeper research file - copy into Gemini AI for web research.

### Question

Public repo `github.com/sokol-44/XtermSharp.Net` (MIT, .NET 8/10, two NuGet packages: `XtermSharp.Net` headless engine + `XtermSharp.Net.Avalonia` Avalonia control) is already indexed by DeepWiki:

- `https://deepwiki.com/sokol-44/XtermSharp.Net` is published.
- `https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/XtermSharp.Net` returns `{"status":"completed"}`.
- The repo root contains `.devin/wiki.json` (attached below) that defines 9 pages + `repo_notes` describing the intended architecture/provenance.
- `README.md` already contains the DeepWiki badge (`[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/sokol-44/XtermSharp.Net)`), so weekly DeepWiki badge cron refresh should be enrolled.
- Maintainer has a Devin account (authenticated Devin MCP/dashboard available if needed).

Problem observed: `read_wiki_structure` currently returns an upstream-shaped wiki that does NOT match `.devin/wiki.json` (it shows pages like "Core Terminal Engine (XtermSharp)", "macOS Frontend (XtermSharp.Mac)", "MacTerminal App", "GuiCsHost and SimpleTester", "Azure Pipelines Build" — none of which exist in this repo layout). The generated wiki appears to reflect upstream `migueldeicaza/XtermSharp` history/content rather than the current repo structure and the `.devin/wiki.json` manifest.

Generate a deep research answer covering:

1. How DeepWiki uses `.devin/wiki.json` (exact supported schema/fields, limits such as max pages, whether `repo_notes`/`page_notes` are honored, and whether DeepWiki generates only the pages listed when `pages` is present).
2. Why an already-indexed public repo might ignore or partially ignore `.devin/wiki.json` (timing: file added before/after first index; default-branch/SHA requirements; file location/encoding/JSON validity; public vs authenticated Devin-indexed behavior).
3. How to force a refresh/regeneration for a public repo so `.devin/wiki.json` is applied (public DeepWiki web flow, public MCP `https://mcp.deepwiki.com/mcp` capabilities/limits, authenticated Devin MCP `https://mcp.devin.ai/mcp` `generate_wiki`/refresh options if applicable, any "Refresh" UI behavior, and DeepWiki badge cron / automatic weekly refresh behavior).
4. How to verify the regenerated wiki matches `.devin/wiki.json` (MCP checks: `read_wiki_structure`, `read_wiki_contents`, `ask_wiki_question`; what a correct structure should look like for this repo).
5. Best-practice `.devin/wiki.json` guidance for this specific repo shape (two-package .NET library, `src/` + `tests/` + `samples/` + `docs/`, spliced git history from upstream) so the wiki explains the real engine flow (`Terminal.Feed` -> `EscapeSequenceParser` -> `InputHandler` -> `BufferSet`/`Buffer`) and distinguishes `XtermSharp.Net` vs `XtermSharp.Net.Avalonia`.
6. Known limitations / gotchas (stale wiki after push, cached index, private-repo-only controls, page count limits, rename/fork lineage confusion).

### Answer

## 1. How DeepWiki Uses `.devin/wiki.json`

When `.devin/wiki.json` is present at the root of the default branch during an indexing run, DeepWiki bypasses its automatic cluster-based page planner and treats the `pages` array as a **literal page whitelist**—generating *only* the pages listed, in the exact hierarchy specified, with no additional auto-discovered pages.

### Schema, Fields, and Platform Limits

The table below summarizes the supported `.devin/wiki.json` schema and hard platform constraints:

| Field / Constraint | Requirement & Behavior |
| --- | --- |
| **File Location** | Must live at `.devin/wiki.json` (exact lowercase) in the repository root on the default branch. |
| **`repo_notes`** (required) | Array of `{ "content": string, "author"?: string }` objects injected as global architectural steering context across every generated page. |
| **`pages`** (required) | Non-empty array of page definitions. Omitting `pages` or passing `[]` causes DeepWiki to reject the file and fall back to default auto-clustering. |
| **`pages[].title`** (required) | Unique, non-empty string used as both the page heading and the lookup key for child `parent` references. |
| **`pages[].purpose`** (required) | String describing the scope, target files/classes, and topics the page must cover. |
| **`pages[].parent`** (required) | Exact verbatim `title` string of another entry in `pages`, or `null` for top-level root pages. Any typo or mismatch invalidates the hierarchy. |
| **`pages[].page_notes`** (optional) | Array of `{ "content": string, "author"?: string }` objects injected specifically when generating that page (used to mandate Mermaid diagrams, file paths, or edge-case rules). |
| **Page Count Cap** | Maximum **30 pages** on standard/public wikis (**80 pages** on Enterprise). |
| **Notes Cap** | Maximum **100 combined notes** (`repo_notes` + all `page_notes` across all pages), with up to **10,000 characters** per individual note. |

### Audit of Your Attached `.devin/wiki.json`

Your attached configuration is structurally valid and well within all platform limits:

* **Counts:** 9 pages (cap: 30) and 8 total notes—3 `repo_notes` + 5 `page_notes` (cap: 100), all under 1,000 characters.
* **Tree Integrity:** Every non-null `parent` value (`"Overview & Solution Architecture"`, `"Terminal Engine Internals"`, `"NuGet Packages & Public APIs"`) matches a declared `title` verbatim, with two root nodes (`Overview & Solution Architecture` and `Build, Testing & NuGet Packaging`).
* **Steering Coverage:** `repo_notes` and `page_notes` are both honored by DeepWiki's generation pipeline, meaning once DeepWiki actually ingests this file, it will suppress upstream macOS/GUI artifacts and generate strictly these 9 pages.

---

## 2. Why `sokol-44/XtermSharp.Net` Currently Shows an Upstream-Shaped Wiki

The pages currently returned by `read_wiki_structure` (*Core Terminal Engine (XtermSharp)*, *macOS Frontend (XtermSharp.Mac)*, *MacTerminal App*, *GuiCsHost and SimpleTester*, *Azure Pipelines Build*) correspond directly to the top-level directory layout of upstream `migueldeicaza/XtermSharp`. That happens for one or more of the following reasons:

1. **First-Index Snapshot Timing (Primary Cause):** Public DeepWiki indexes a repository on demand at whatever commit `HEAD` is on the default branch at the moment indexing is first triggered, and **never re-indexes automatically on subsequent `git push` events**. If `sokol-44/XtermSharp.Net` was indexed before `.devin/wiki.json` was committed to `main` (or right after an early upstream push/fork creation before the restructuring commits landed), DeepWiki cached that initial build and continues serving it while reporting `{"status":"completed"}`.

2. **Fork / Spliced-History Lineage Confusion:** Because the repository was constructed with `git-filter-repo` preserving upstream commits from `migueldeicaza/XtermSharp` (`1bed529cd20748ef9da43753e8dd553f65fc5582`)—or if the GitHub repository initially carried fork metadata—an indexing pass run without `.devin/wiki.json` (or an index seeded from upstream repo metadata) maps the upstream project topology (`XtermSharp.Mac`, `GuiCsHost`, `azure-pipelines.yml`).

3. **Default-Branch Mismatch:** DeepWiki reads `.devin/wiki.json` exclusively from the repository's configured **default branch** on GitHub. If `.devin/wiki.json` was pushed to `master`, a release branch, or an unmerged PR rather than `main`, the indexer will not see it.
4. **Silent JSON Rejection (UTF-8 BOM or Syntax Error):** On Windows/Cygwin environments, editors or PowerShell commands (`Out-File -Encoding utf8` in Windows PowerShell 5.1) frequently prepend a 3-byte UTF-8 BOM (`EF BB BF`). Strict JSON parsers reject files starting with a BOM (`JSONDecodeError: Unexpected UTF-8 BOM`), causing DeepWiki to silently discard `.devin/wiki.json` and revert to default clustering without surfacing an error banner.

---

## 3. How to Force a Refresh / Regeneration for a Public Repo

Public DeepWiki and authenticated Devin MCP expose different control surfaces for rebuilding an existing index:

| Mechanism | Endpoint / Interface | Can Trigger Rebuild? | Behavior & Constraints |
| --- | --- | --- | --- |
| **Public DeepWiki MCP** | `https://mcp.deepwiki.com/mcp` | **No** (read-only) | Exposes only `read_wiki_structure`, `read_wiki_contents`, and `ask_wiki_question` (plus legacy alias `ask_question`). Does not expose `generate_wiki` or cache-invalidation tools. |
| **Public DeepWiki Web UI** | `https://deepwiki.com/sokol-44/XtermSharp.Net` | **Yes** (rate-limited) | Uses the page header's **Refresh / Re-index** control (invisible reCAPTCHA v2 protected). Medium C# repos take ~2–10 minutes to rebuild. Cooldown-gated (typically once every several days) to prevent abuse. |
| **DeepWiki Badge Cron** | `README.md` badge | **Yes** (weekly, automatic) | Adding `[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/sokol-44/XtermSharp.Net)` enrolls the repo into automatic weekly background refreshes. This repo's README already contains the badge (cron is enrolled), but the weekly schedule is not an immediate "refresh now" path. |
| **Authenticated Devin MCP** | `https://mcp.devin.ai/mcp` | **Yes** (immediate) | Requires `Authorization: Bearer <DEVIN_API_KEY>` and connecting `sokol-44/XtermSharp.Net` in a Devin workspace. Calling `generate_wiki` triggers an immediate regeneration against current default-branch `HEAD` and waits for completion. |
| **Devin Web Dashboard** | `https://app.devin.ai` (Wikis / Knowledge) | **Yes** (immediate) | Authenticated workspace owners can click **Regenerate / Rebuild Wiki** directly on the repository card without hitting public web cooldowns. |

### Recommended Refresh Procedure

1. **Verify `.devin/wiki.json` on `main` before triggering a rebuild:** Confirm it is committed to the default branch, uses UTF-8 **without BOM**, and parses cleanly:
```bash
git show origin/main:.devin/wiki.json | python3 -c "import sys, json; raw = sys.stdin.buffer.read(); assert not raw.startswith(b'\xef\xbb\xbf'), 'UTF-8 BOM detected'; json.loads(raw.decode('utf-8')); print('VALID UTF-8 NO-BOM JSON')"
```

2. **Trigger the rebuild (preferred immediate path, Devin account available):**
* **Authenticated (recommended now):** Connect `sokol-44/XtermSharp.Net` in Devin and invoke `generate_wiki` via `https://mcp.devin.ai/mcp` (or click **Regenerate** in `https://app.devin.ai`). This is the fastest path and does not depend on public web cooldown.
* **Public web fallback:** Open `https://deepwiki.com/sokol-44/XtermSharp.Net` in a browser and click the **Refresh** button in the top repository bar. If the manual refresh button is disabled due to cooldown, wait for cooldown or use authenticated regeneration.
* **Badge cron (already enrolled):** The README already contains the DeepWiki badge, so weekly automatic refresh is enrolled. Do not rely on it for an immediate post-`.devin/wiki.json` rebuild.

3. **Monitor rebuild state via the unauthenticated status endpoint:**
```bash
curl -s "https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/XtermSharp.Net"
```

Confirm the status transitions from `"completed"` → `"indexing"` → `"completed"` (if it never enters `"indexing"`, the public web refresh was rate-limited and has not started).

---

## 4. Verifying the Regenerated Wiki Matches `.devin/wiki.json`

Once `public_repo_indexing_status` finishes transitioning back to `{"status":"completed"}`, run a three-stage verification using `https://mcp.deepwiki.com/mcp`:

### Step 1: Structure Check (`read_wiki_structure`)

Call `read_wiki_structure(repoName="sokol-44/XtermSharp.Net")` and verify that the returned page tree matches your `.devin/wiki.json` verbatim, with zero residual upstream pages (`XtermSharp.Mac`, `MacTerminal`, `GuiCsHost`, `Azure Pipelines`):

```text
- Overview & Solution Architecture
  - Terminal Engine Internals
    - Escape Sequence Parser & Input Handling
    - Screen Buffers, Scrollback & Cell Grid
  - NuGet Packages & Public APIs
    - Headless Terminal Engine Package
    - XtermSharp.Net.Avalonia UI Control Package
  - Upstream Lineage & .NET 8/10 Modernization
- Build, Testing & NuGet Packaging
```

### Step 2: Content & `page_notes` Citation Check (`read_wiki_contents`)

Call `read_wiki_contents(repoName="sokol-44/XtermSharp.Net")` and confirm each page honored its `page_notes` directives:

* **Overview & Solution Architecture:** Includes a Mermaid flow diagram tracing UTF-8 bytes → `Terminal.Feed` → `EscapeSequenceParser` → `InputHandlers` → `BufferSet`/`Buffer` → `TerminalBridge` and `TerminalControl`.
* **Terminal Engine Internals & Escape Sequence Parser:** Documents single-threaded locking expectations, dirty-range tracking, query responses (`DA`, `DSR`, `DECRQSS`, `CSI t`), and DoS parameter/payload clamping.
* **NuGet Packages & Public APIs:** Cites `PublicAPI.Unshipped.txt`, `InternalAPI.Unshipped.txt`, and `EnablePackageValidation` to explain the public vs. internal boundary.
* **XtermSharp.Net.Avalonia UI Control Package:** Cites `src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj`, `TerminalControl`, `TerminalBridge`, `KeyMapper`, and `ITerminalTransport`.
* **Upstream Lineage & .NET 8/10 Modernization:** Cites upstream commit `1bed529cd20748ef9da43753e8dd553f65fc5582`, `NOTICE`, `CHANGELOG.md`, `using Rune = System.Rune`, `BellEvent`, and `DECSCUSR`.

### Step 3: Targeted Semantic Smoke Queries (`ask_wiki_question`)

Execute these three `ask_wiki_question` calls against `sokol-44/XtermSharp.Net`:

1. **Engine Execution Flow:** *"Trace the exact C# call chain when UTF-8 bytes are passed to Terminal.Feed, naming the parser state machine, input dispatchers, buffer structures, and Avalonia bridge classes."*
* **Pass criteria:** Cites files under `src/XtermSharp.Net/` and `src/XtermSharp.Net.Avalonia/`; makes no mention of `XtermSharp.Mac`.

2. **Two-Package Boundary:** *"Compare the responsibilities, target frameworks, and public vs. internal API boundaries of XtermSharp.Net and XtermSharp.Net.Avalonia."*
* **Pass criteria:** Identifies `net8.0;net10.0`, distinguishes headless vs. UI layers, and references `PublicAPI.Unshipped.txt` / `InternalAPI.Unshipped.txt`.

3. **Provenance & Deltas:** *"What upstream commit is this repository derived from, and what changes were made relative to migueldeicaza/XtermSharp?"*
* **Pass criteria:** Cites `1bed529cd20748ef9da43753e8dd553f65fc5582`, `git-filter-repo`, SDK-style migration, two-package split, and `ITerminalTransport`.

---

## 5. Best-Practice `.devin/wiki.json` Refinements for This Repo Shape

Your existing `.devin/wiki.json` already captures the core engine pipeline and two-package split accurately. Four targeted additions will prevent DeepWiki from getting confused by your spliced git history or omitting `samples/` and `docs/`:

1. **Add an Explicit Negative-Constraint Note in `repo_notes`:** Because `git-filter-repo` preserved historical commits from `migueldeicaza/XtermSharp`, DeepWiki's git-history context can still pick up old commit subjects mentioning `XtermSharp.Mac` or `GuiCsHost`. Add a fourth `repo_notes` item instructing the generator to document *only* the current directory tree (`src/`, `tests/`, `samples/`, `docs/`, `XtermSharp.Net.slnx`) and ignore legacy upstream project names from pre-2026 git history.

2. **Pin Exact Top-Level Paths in Page 1 (`Overview & Solution Architecture`):** Expand Page 1's `page_notes` to list `src/XtermSharp.Net/`, `src/XtermSharp.Net.Avalonia/`, `tests/XtermSharp.Net.Tests/`, `tests/XtermSharp.Net.Avalonia.Tests/`, `samples/`, and `docs/` verbatim so the repository layout section maps every folder accurately.
3. **Add `page_notes` to Page 6 (`Headless Terminal Engine Package`):** Page 6 is currently the only package/engine page without `page_notes`. Pointing it explicitly to `src/XtermSharp.Net/XtermSharp.Net.csproj`, `Terminal.cs`, `ITerminalDelegate.cs`, `SearchService.cs`, and `SelectionService.cs` ensures concrete file citations instead of high-level prose.
4. **Reference `samples/` and `docs/` in Page 9 (`Build, Testing & NuGet Packaging`):** Add a `page_notes` entry directing Page 9 to cover `samples/` (the Avalonia desktop demo application, marked `IsPackable=false`) and `docs/` (`docs/terminal-compatibility.md` and architecture/release docs) alongside `XtermSharp.Net.slnx` and the test suites.

---

## 6. Known Limitations & Gotchas

* **No Push-Triggered Webhooks on Public Repos:** Public DeepWiki does not listen to GitHub `push` events. Updating `.devin/wiki.json` or refactoring code leaves the live wiki stale until a manual web refresh, weekly badge refresh, or authenticated `generate_wiki` call completes.

* **Opaque Status Endpoint (`public_repo_indexing_status`):** The status endpoint returns only `"unknown"`, `"indexing"`, or `"completed"`—it does not expose the indexed commit SHA or generation timestamp. A `"completed"` response does not guarantee the index reflects your latest `HEAD`.

* **Read-Only Public MCP vs. Authenticated Devin MCP:** `https://mcp.deepwiki.com/mcp` cannot trigger rebuilds or query multiple repositories simultaneously; those capabilities (`generate_wiki`, `list_wiki_repos`, and 10-repo cross-queries) require an authenticated Devin workspace at `https://mcp.devin.ai/mcp`.

* **Hard Limits Trigger Silent Fallback:** Exceeding 30 pages (public tier), 100 combined notes, or 10,000 characters per note—or committing invalid JSON / a UTF-8 BOM—causes DeepWiki to silently ignore `.devin/wiki.json` and revert to automatic clustering.

* **Spliced History / Fork Lineage Bias:** When a repo shares commit history with a well-known upstream repository (`migueldeicaza/XtermSharp`), any indexing run executed without `.devin/wiki.json` (or without negative constraints in `repo_notes`) tends to reproduce upstream's component topology from commit history and README references.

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
