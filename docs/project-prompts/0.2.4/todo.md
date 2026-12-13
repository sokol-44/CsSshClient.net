# 0.2.4 TODO - DeepWiki integration

Source: `plan.md` (this folder) + `../../../../docs/work-items/deepwiki-integration-plan.md`.
Question files (existing, no new question file needed): `../0.2.0/question-deepwiki-indexing.md`, `../0.2.0/question-deepwiki-wiki-json-integration.md`.

## A. README alignment
- [x] Add DeepWiki badge near top of `README.md` (`sokol-44/CsSshClient.net`).
- [x] Fix README Architecture section (remove in-repo Terminal project; document Desktop -> Core/Ssh + Desktop -> XtermSharp.Net.Avalonia; `SshTerminalTransportAdapter` bridges `ISshSession -> ITerminalTransport`).
- [x] Verify/fix README Technologies versions against `Directory.Build.props`/csproj (XtermSharp 0.2.3, Avalonia 12.2.1, Test SDK 18.13.0, runner 4.0.1-4.0.2).

## B. `.devin/wiki.json`
- [x] Add `/.devin/wiki.json` (UTF-8 no BOM, valid JSON) using work-item draft as starting point.
- [x] Verify cited class/file names exist (`SshNetSession`, `KnownHostsVerifier`, `AuthenticationPromptBridge`, `JsonSessionStorage`, `SshTerminalTransportAdapter`, `MainWindowViewModel`, etc.).
- [x] Confirm page tree/notes stay within limits (7 pages, 9 note objects, no BOM, JSON valid).

## C. Docs hygiene
- [x] Add `CsSshClient.net` DeepWiki link to `docs/references.md` (validate after refresh).
- [x] Clean stale "Phase 6 pending / vendored source in ..." wording in `docs/references.md`.

## D. Index/refresh
- [x] Confirm repo is public (`sokol-44/CsSshClient.net`).
- [x] Commit on default branch (`master`) and tag/push.
- [ ] Trigger DeepWiki refresh (web UI or authenticated Devin MCP).
- [ ] Poll indexing status to `completed`.

## E. Validation
- [ ] `read_wiki_structure` matches `.devin/wiki.json` (7 pages, no unrelated pages).
- [ ] `read_wiki_contents` cites real paths/classes; terminal semantics attributed to XtermSharp.Net.
- [ ] `ask_wiki_question` smoke tests pass (SSH connect/host-key TOFU; keyboard/terminal I/O flow; persisted files/no passwords; out-of-scope vs mRemoteNG).

## Release/meta
- [x] Bump version/changelog/tag to `0.2.4`.
