# 0.2.4 Plan - DeepWiki integration

Version: CsSshClient.net 0.2.4 (docs/repo-metadata; no runtime behavior change).
Source work item: `../../../../docs/work-items/deepwiki-integration-plan.md`.
Knowledge base (existing question files): `../0.2.0/question-deepwiki-indexing.md`, `../0.2.0/question-deepwiki-wiki-json-integration.md`.

## Goal

Add DeepWiki integration for `sokol-44/CsSshClient.net` so the public DeepWiki index produces an accurate, source-cited wiki for this repository, and maintainers can refresh/validate it after documentation or structure changes.

Success criteria (from work item):
- `https://deepwiki.com/sokol-44/CsSshClient.net` is indexed.
- `https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/CsSshClient.net` returns `{"status":"completed"}` after refresh.
- Generated wiki structure matches `.devin/wiki.json` (only declared pages, correct hierarchy).
- `ask_wiki_question` answers cite real CsSshClient.net classes/files (`SshNetSession`, `KnownHostsVerifier`, `SshTerminalTransportAdapter`, `MainWindowViewModel`) and do not describe out-of-scope mRemoteNG features.

## Current facts (verified 2026-12-13)

- Current version is `0.2.3` (`Directory.Build.props`, changelog tag `v0.2.3`); this plan targets 0.2.4.
- No `.devin/wiki.json` / no `.devin/` folder in `CsSshClient.net`.
- `README.md` has no DeepWiki badge. README architecture section is stale (shows in-repo `Terminal` project / `Ssh  Core  Terminal` diagram and Terminal described as vendored XtermSharp engine) and conflicts with current state (terminal is external NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia [0.2.3]`; Desktop bridges `ISshSession -> ITerminalTransport` via `SshTerminalTransportAdapter`).
- `README.md` Technologies table shows terminal row as `0.2.3` package but trailing version column `0.2.0` (stale/misleading) and Avalonia/Test SDK versions may drift from csproj; verify against `Directory.Build.props`/csproj before editing.
- `docs/references.md` already contains DeepWiki MCP links and an entry for `sokol-44/XtermSharp.Net`, but still contains stale "Phase 6 pending / vendored source in ..." wording for the extracted terminal library section. It does not yet include this repo's own DeepWiki link.
- `docs/development/architecture.md` is aligned and is the source of truth for boundaries.
- Public DeepWiki MCP is read-only (`read_wiki_structure`, `read_wiki_contents`, `ask_wiki_question`). Public indexing refresh is not push-triggered; use web Refresh / authenticated Devin generate_wiki / badge cron (not immediate).

## Scope

### A. README alignment (before refresh)
- [x] Add DeepWiki badge near top: `[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/sokol-44/CsSshClient.net)`.
- [x] Fix Architecture section to match current reality: remove in-repo `Terminal` project from diagram/text; show Desktop -> Core/Ssh and Desktop -> XtermSharp.Net.Avalonia (NuGet) with `SshTerminalTransportAdapter` bridging `ISshSession -> ITerminalTransport`; Core owns interfaces; Ssh implements transport.
- [x] Verify/update Technologies table versions against csproj/Directory.Build.props (XtermSharp row, Avalonia, test packages) and remove stale trailing `0.2.0` marker.
- [x] Keep "Reasons" factual; do not add speculative features.

### B. Add `.devin/wiki.json` (primary)
- [x] Create `.devin/wiki.json` (UTF-8, no BOM), valid JSON, within DeepWiki limits (7 pages, 9 note objects).
- [x] `repo_notes` must state: lightweight PuTTY-inspired SSH desktop client (.NET 10, Avalonia 12, SSH.NET, external XtermSharp.Net terminal packages); not mRemoteNG; no folder trees/docking/vault/SFTP browser; passwords/passphrases never stored.
- [x] `repo_notes` must pin dependency boundaries: Core (BCL-only) <- Ssh/Desktop; Desktop composition root + MVVM/DI; terminal external NuGet; `SshTerminalTransportAdapter` bridges `ISshSession -> ITerminalTransport`.
- [x] `repo_notes` must name key code paths/classes (`SshNetSession`, `KnownHostsVerifier`, `AuthenticationPromptBridge`, `JsonSessionStorage`, `SshTerminalTransportAdapter`, `MainWindowViewModel`).
- [x] Pages cover only real current structure (`src/`, `tests/`, `docs/`, `tools/`) and avoid speculative features.
- [x] Start from draft in work item; verify cited class/file names against current code before commit.

### C. Docs hygiene
- [x] `docs/references.md`: add this repo's DeepWiki link (`https://deepwiki.com/sokol-44/CsSshClient.net`) after indexing is confirmed; clean stale "Phase 6 pending / vendored source in ..." wording where inaccurate (keep historical notes only if clearly marked).
- [x] Confirm `docs/development/architecture.md` remains source of truth (no change expected).

### D. Trigger indexing / refresh
- [x] Confirm repo is public.
- [ ] Commit `.devin/wiki.json` + README/docs fixes on default branch (`master`).
- [ ] Trigger DeepWiki refresh (web UI or authenticated Devin MCP `generate_wiki`).
- [ ] Poll status: `curl -s "https://api.devin.ai/ada/public_repo_indexing_status?repo_name=sokol-44/CsSshClient.net"` until `completed`.

### E. Validate generated wiki
- [ ] `read_wiki_structure` for `sokol-44/CsSshClient.net` matches the 7-page tree and has no unrelated pages.
- [ ] `read_wiki_contents` cites real paths/classes and attributes terminal semantics to XtermSharp.Net (not CsSshClient internals).
- [ ] `ask_wiki_question` smoke tests:
  - "How does CsSshClient.net establish an SSH session and handle host-key verification?" (expect `SshNetSession`, `KnownHostsVerifier`, TOFU/known_hosts.json)
  - "How does keyboard/terminal I/O flow from the Avalonia UI to the SSH session?" (expect Desktop bridge, `SshTerminalTransportAdapter`, `ISshSession`/`ITerminalTransport`)
  - "What data files does CsSshClient.net persist and does it store passwords?" (expect sessions.json/known_hosts.json, no passwords/passphrases)
  - "What is out of scope compared with mRemoteNG?" (expect no folder tree/docking/vault/full SFTP browser)

## Risks / gotchas
- Stale index after push (no push-triggered rebuild for public repo); `completed` does not prove latest commit indexed.
- Silent `.devin/wiki.json` fallback on invalid JSON/BOM/wrong path/branch/limit breach.
- README/docs drift can poison generated wiki.
- Naming drift: verify class names before freezing `page_notes` citations.

## Out of scope
- Changing application behavior.
- Adding Devin-authenticated automation/secrets to CI.
- Private fork/mirror indexing.
- Bumping app version/changelog until 0.2.4 is actually shipped.
