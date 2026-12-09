# 0.2.0 Research Gate — R1–R7 Findings

All research gate items (R1–R7) are resolved below. Evidence artifacts:
`provenance-report.txt` (console capture) and `Find-XtermSharpOrigin.ps1` (reproducible sweep).

## R1 — Vendor provenance (BLOCKING GATE, resolved)

**Method:** `pwsh -NoProfile -File docs/project-prompts/0.2.0/Find-XtermSharpOrigin.ps1`
(script from `question-xtermsharp-vendor-provenance.md`), executed against a full mirror of
`https://github.com/migueldeicaza/XtermSharp.git` including `refs/pull/*/head`, with the local
vendor commit `14f33d3` and its historical engine path
`src/LightSshClient.Terminal/XtermEngine/` (37 files).

**DAG scanned:** 134 commits touching `XtermSharp/` (branches, tags, PR heads).

**Result:** top-ranked candidate is the claimed pin `1bed529cd20748ef9da43753e8dd553f65fc5582`
(2020-12-04, `master`) with 29/37 raw blob matches; next best is `a1ee30d40db1` at 28/37.
No upstream commit (or PR head) matches all 37 vendored blobs, and the 7 divergent blobs do not
exist anywhere in the upstream object database — so the divergence is **local**, not mixed
vendoring.

**Forensic outcome: B (base pin + local edits), with an EOL sub-class for 4 files.**

| Class | Count | Files | Cause |
|---|---|---|---|
| `EXACT` | 29 | (see table) | byte-identical to `1bed529` |
| `EOL-ONLY` | 4 | `Buffer.cs`, `ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs` | upstream blob contains CRLF in places (e.g. `Buffer.cs`: 154 CRs); the vendor import re-saved them as LF |
| `EDITED` | 3 | `InputHandlers/InputHandler.cs`, `SelectionService.cs`, `Terminal.cs` | documented vendor edits (below) |
| `N/A` | 1 | `LICENSE` | upstream MIT `LICENSE` copied from repo root into the vendor dir at `3b793341` |

Documented vendor edits (all inside the vendor commit `14f33d3`):

- `InputHandlers/InputHandler.cs`, `SelectionService.cs`: `+using Rune = System.Rune;`
  (comment: net10 `ImplicitUsings` makes bare `Rune` ambiguous with `System.Text.Rune`).
- `Terminal.cs`: `+public event Action<Terminal> BellEvent;` and
  `internal void Bell() => BellEvent?.Invoke(this);` (upstream swallowed BEL);
  `+public CursorStyle CursorStyle { get; private set; }`,
  `+public event Action<Terminal, CursorStyle> CursorStyleChanged;` and the
  `SetCursorStyle` body (upstream ignored DECSCUSR).
- The 3 edited files also lost their UTF-8 BOM during vendoring.

Vendor-drop shape vs upstream `XtermSharp/` (39 files at `1bed529`):
excluded `GlobalSuppressions.cs`, `Pty.cs`, `XtermSharp.csproj`; added `LICENSE`.

**Decision:** pin `1bed529cd20748ef9da43753e8dd553f65fc5582`. Do **not** rewrite upstream blobs
(preserves upstream object-hash verifiability); the vendor-import commit keeps the EOL/id-adds
delta and is documented in `NOTICE` + `docs/history-import.md`.

### Per-file provenance table (`14f33d3` vendor dir vs `1bed529:XtermSharp/`)

| File | Local blob (14f33d3) | Upstream blob (1bed529) | Status |
|---|---|---|---|
| Buffer.cs | e07fc55ed68fbc9b6e5eb83fbf9b2a3d9bd66da2 | ec008ef813058bf10c57c000d9a438720e4845f3 | EOL-ONLY |
| BufferLine.cs | 9257e9d1219589ae7e12dba31da4f45835eb835f | 9257e9d1219589ae7e12dba31da4f45835eb835f | EXACT |
| BufferSet.cs | e0dedce9063937db3d1c8258424f0fc44be16632 | e0dedce9063937db3d1c8258424f0fc44be16632 | EXACT |
| CharacterAttribute.cs | fb3a0e4929c7c491a6dc2227ecc472d3b20f7ac6 | fb3a0e4929c7c491a6dc2227ecc472d3b20f7ac6 | EXACT |
| CharData.cs | bc5c936f9565f7ecc29ede9c5b19e3a8baf4df83 | bc5c936f9565f7ecc29ede9c5b19e3a8baf4df83 | EXACT |
| CharSets.cs | 5b11fbe2941c3d92520b0ed1c5154384dfe928a3 | 5b11fbe2941c3d92520b0ed1c5154384dfe928a3 | EXACT |
| CharWidth.cs | 698675bca513e4088c1da4e336bfbdd2ea8f9b2a | 698675bca513e4088c1da4e336bfbdd2ea8f9b2a | EXACT |
| Colors.cs | 6d3708f0daf2111b7611f5039a5035f661b0fba1 | 6d3708f0daf2111b7611f5039a5035f661b0fba1 | EXACT |
| ControlCodes.cs | 4431ceb264c585faea92c421108862c9a27809ad | 4431ceb264c585faea92c421108862c9a27809ad | EXACT |
| EscapeSequenceParser.cs | c5d106b1a5f775751625c252fcba9a73defbdec5 | c5d106b1a5f775751625c252fcba9a73defbdec5 | EXACT |
| EscapeSequences.cs | b8ca84108ffdda927f5b4eabdfa0a00b4dbcb99a | b8ca84108ffdda927f5b4eabdfa0a00b4dbcb99a | EXACT |
| InputHandlers/CsiCommandExtensions.cs | 9bc7a7d61ba39219515bcb3cb5939a145ce6ef2b | 9bc7a7d61ba39219515bcb3cb5939a145ce6ef2b | EXACT |
| InputHandlers/DECRQSS.cs | baabead307cb8b7c3753437fdca3221a316f6077 | baabead307cb8b7c3753437fdca3221a316f6077 | EXACT |
| InputHandlers/InputHandler.cs | f33abbaaae8b65ee4150b2c0c0a85e22ec5114c8 | 61409fcb246388d10aeb282204d5d00520ffac5b | EDITED |
| InputHandlers/TerminalBufferManipulationCommandExtensions.cs | 6d58a71a3bcc7f877ed42f616acaaabd4141160b | 6d58a71a3bcc7f877ed42f616acaaabd4141160b | EXACT |
| InputHandlers/TerminalCommandExtensions.cs | dd35969433d58652e0f12a3e5dd80eb16d9aeeed | dd35969433d58652e0f12a3e5dd80eb16d9aeeed | EXACT |
| InputHandlers/TerminalModeSetExtensions.cs | 56b7325c530e2b2e2ed87514524f62b01e21f449 | 56b7325c530e2b2e2ed87514524f62b01e21f449 | EXACT |
| InputHandlers/TerminalStatusCommandExtensions.cs | f5835e9539c4fe0f83081ca48b2c04d5495b9acb | f5835e9539c4fe0f83081ca48b2c04d5495b9acb | EXACT |
| ITerminalDelegate.cs | b3aa79c21d339d7fb8364340bd5fb38495a36e9d | b3aa79c21d339d7fb8364340bd5fb38495a36e9d | EXACT |
| LICENSE | 1a697cfd90f109c7978c8a5685963b237f56adbd | — (upstream root) | N/A |
| Line.cs | c808c03c82b9a7359458a1345ede8b787a91dd49 | c808c03c82b9a7359458a1345ede8b787a91dd49 | EXACT |
| LineFragment.cs | cf1d30c7c18ab45432035f9a7edd8cdb8c262324 | cf1d30c7c18ab45432035f9a7edd8cdb8c262324 | EXACT |
| MouseMode.cs | e11aa0f7c1237a9fba268b450c12b32ec05a036a | e11aa0f7c1237a9fba268b450c12b32ec05a036a | EXACT |
| MouseModeExensions.cs | d425031b066aab5bdf649f3e29ac989dbf1b30ca | d425031b066aab5bdf649f3e29ac989dbf1b30ca | EXACT |
| MouseProtocolEncoding.cs | 0f5b9c49a32734a72df8c39ec33da965d05943b7 | 0f5b9c49a32734a72df8c39ec33da965d05943b7 | EXACT |
| ReadingBuffer.cs | fd38dd1ca1a468451f45f7639f513064a22134da | fd38dd1ca1a468451f45f7639f513064a22134da | EXACT |
| ReflowNarrower.cs | b26e534d178d99265d9a91200a352147fb4c8bdb | fcc078323f9bbd8767d0eecd5a8b4d8de689645d | EOL-ONLY |
| ReflowStrategy.cs | 493efd3b566512481f38a7fb06ccc774fb9b5eb5 | 8f4a401b7aeb347d6f320cb98843b13750f0a91e | EOL-ONLY |
| ReflowWider.cs | 37effd07229fa9d0ba508af26287cad016b1ca1d | ef889c3240db04397b3770ee10910e6562154d1f | EOL-ONLY |
| Renderer/Renderer.cs | 115ca9d4a86bde3a855509422b91792e2c741e70 | 115ca9d4a86bde3a855509422b91792e2c741e70 | EXACT |
| SearchService.cs | 337c5fb700967ed74e23e34839a37f14d978045c | 337c5fb700967ed74e23e34839a37f14d978045c | EXACT |
| SelectionService.cs | 51e3c117a128e68ad742fa322cae6b1fbff20416 | 32b53008f559811501ce443b46c7baa71c294e49 | EDITED |
| Terminal.cs | a783b5e8043df53efb2239b235052996610a447d | 9bbaa02b681a15492203170fd6fae10e7f466ce7 | EDITED |
| TerminalOptions.cs | 2824d595ca721824b41d3d02b075ab0d71e5af45 | 2824d595ca721824b41d3d02b075ab0d71e5af45 | EXACT |
| Utils/CircularList.cs | f3bacbc7d62b129086f436ac47da4f419cee3e94 | f3bacbc7d62b129086f436ac47da4f419cee3e94 | EXACT |
| Utils/RuneExt.cs | 319e5819128d846a684e332e761ef270d551f82e | 319e5819128d846a684e332e761ef270d551f82e | EXACT |
| WindowManipulationCommand.cs | 42231d9314542ed04cf209a954c5305080e86288 | 42231d9314542ed04cf209a954c5305080e86288 | EXACT |

## R2 — `git-filter-repo` splice recipe (resolved)

`git-filter-repo` is installed **only** as Python module 2.47.0 (`python -m git_filter_repo`;
no `filter-repo` on PATH). Recipe as scripted in `Build-XtermSharpRepo.ps1`
(from `question-git-history-splice.md`), run from `docs/project-prompts/0.2.0/`:

- Pass 1 (upstream): fresh clone, `checkout -B main 1bed529…`, delete `refs/tags/*`,
  `refs/remotes/*`, `refs/replace/*`, then
  `python -m git_filter_repo --refs refs/heads/main --path XtermSharp/ --path-rename XtermSharp/:src/XtermSharp.Net/ --force`
  (default `--prune-empty=always`, `--prune-degenerate=always`).
- Pass 2 (local): `git clone --no-local` of the parent repo at `HEAD`, delete tags/remotes/
  original refs, then keep **both** historical engine paths and map each directly to
  `src/XtermSharp.Net/` (two `--path-rename` rules; no chaining because neither destination is
  also a source).
- Pass 2b: CRLF drift probe `git diff [--ignore-cr-at-eol] <upstream-tip> <local-root>`;
  normalize only if raw > eol-only. Measured: raw 11 vs eol-only 7 → the difference is upstream
  CRLF that the vendor import re-saved as LF, so the local blob-callback is a no-op by design.
  Upstream blobs stay byte-identical (hash-verifiable against GitHub).
- Pass 3: `git remote add local-filtered <local-stage>`, `git fetch`, `git replace --graft
  <local-root> <upstream-tip>`, `git reset --hard <local-tip>`, then
  `python -m git_filter_repo --refs refs/heads/main --replace-refs delete-no-add --force`
  and `git remote remove local-filtered`.
- Verification: no `refs/replace/*`, `git rev-parse HEAD` == `git --no-replace-objects rev-parse
  HEAD`, upstream tip is an ancestor, `git fsck --full`, unique-identity audit, `git log
  --follow` and `git blame` probes on `src/XtermSharp.Net/Terminal.cs`.
- Branch name: `main` (fork clone default `master` is replaced by the spliced `main`; GitHub
  default-branch rename is a manual post-push step — recorded in the todo gap register).

## R3 — NuGet publishing path (resolved)

Adopt **NuGet.org Trusted Publishing (OIDC)** with
`NuGet/login@v1`, GitHub environment `nuget-release`, repository variable `NUGET_USER`, and a
nuget.org policy scoped to `sokol-44/XtermSharp.Net`, workflow filename `release.yml`, first-push
glob `XtermSharp.Net*`. Pack with `<SymbolPackageFormat>snupkg</SymbolPackageFormat>`, verify with
`dotnet nuget verify`, push with `--skip-duplicate`. Fallback if the policy cannot be created
before the first release: `NUGET_API_KEY` repository secret + `dotnet nuget push` (same command
line). Note recorded from research: `dotnet nuget verify` cannot validate `.snupkg` straight from
disk, so the workflow verifies the `.nupkg` (and inspects the `.snupkg` contents explicitly).

## R4 — DeepWiki indexing (resolved)

Public repos are indexed on demand from `https://deepwiki.com/<owner>/<repo>` (badge click) or by
the weekly refresh; `generate_wiki` is private/authenticated-mode only, so the public flow is
`read_wiki_structure` / `read_wiki_contents` / `ask_wiki_question` against
`https://mcp.deepwiki.com/mcp`, polled through
`https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/XtermSharp.Net`.
Wiki shape is driven by `README.md` + `.devin/wiki.json` (9 pages). Indexing latency is outside
our control → external verification step, not a build gate.

## R5 — Avalonia 12.1.6 on `net8.0` (resolved)

Verified in the local NuGet cache: `Avalonia`, `Avalonia.Skia`, `Avalonia.Headless.XUnit`
12.1.6 all ship `lib/net8.0` and `lib/net10.0`. `Avalonia.Headless.XUnit` 12.1.6 is used
successfully with `xunit.v3` 3.2.2 in the parent repo (`xunit.v3.mtp-off`), so the new repo
pins `xunit.v3.mtp-off 3.2.2` + `xunit.runner.visualstudio 4.0.1` +
`Microsoft.NET.Test.Sdk 18.12.0` and `.UseSkia()` + `UseHeadlessDrawing = false` for pixel tests.
Avalonia package gets `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>`; class-library only,
no `Avalonia.Desktop`/theme references.

## R6 — `NStack.Core 0.12.0` (resolved: keep)

Direct usage is real and non-trivial: `Buffer.cs`, `BufferLine.cs`, `EscapeSequenceParser.cs`,
`InputHandler.cs` consume `NStack` (`ustring`, `Rune` shim), and `SelectionService.cs` uses
`NStack.ustring.Make(...)` plus `NStack.ustring` fields. Replacing it with `System.Text.Rune`
would be a behavioral rewrite of the vendored parser, which the 0.2.0 scope forbids.
**Decision:** keep `NStack.Core 0.12.0` for both TFMs; record as a follow-up candidate
(`docs/todo/`), not a 0.2.0 change.

## R7 — Upstream `Tests/` disposition (resolved: do not import)

Upstream tests are `netcoreapp2.1` + xunit 2.4 (`Tests.csproj`, 8 `EscTests/*` files + 3
helpers) and target the old public `Terminal` surface. Importing them would drag a dead TFM and a
second test stack into the repo. **Decision:** drop them; the new suite reproduces and exceeds
that coverage via the parent's 76 xterm.js fixtures, vttest-style scenarios, DoS/bounds tests and
fuzz-crash replays (Task 6). Recorded in `docs/history-import.md` together with the exact
upstream test inventory so it stays auditable.

## R8 - Internal API tracking in PublicApiAnalyzers (resolved: not available)

Task 5 requires PublicAPI.Unshipped.txt **and** InternalAPI.Unshipped.txt to track the
surface exposed through `InternalsVisibleTo`. Investigation of
Microsoft.CodeAnalysis.PublicApiAnalyzers (4.14.0, the version NuGet resolves; 3.11.0 does not
exist) shows the package enforces only the public surface:

- the analyzer assembly contains no `InternalsVisibleTo` string, so it cannot discover which
  internals leak out of the assembly;
- `InternalAPI.Shipped.txt` / `InternalAPI.Unshipped.txt` are recognised file names, but a
  bogus symbol in `InternalAPI.Unshipped.txt` produces no `RS0017`, and a real internal symbol
  produces no `RS0016` — the files are never validated;
- `dotnet_code_quality.api_surface = all` (set in the repository `.editorconfig`) changes
  nothing for internals.

**Decision:** keep both `InternalAPI.*.txt` files wired as `AdditionalFiles` (header only) so
they become live the moment the analyzer supports internal tracking, and pin the internal surface
with `InternalsVisibleTo` + the conformance suite instead. Evidence and reproduction steps:
`src/XtermSharp.Net/docs/verification/task5-api-surface.md`.