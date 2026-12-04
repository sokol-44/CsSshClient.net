# UI & Desktop — Gap Register

Spec source: `docs/project-prompts/0.1.36-add-ui-interface-changes.md`

## Deferred / non-goals (0.1.36)
- Consolas, Courier New: proprietary Microsoft fonts; not bundled and no longer offered as a
  named entry. 0.1.39 removed the selectable "System default" entry, so the combo lists only
  bundled faces; the renderer keeps an internal system monospace chain as a last-resort
  fallback when a bundled face fails to parse.
- Structured negotiated cipher/KEX/compression and live forwarded bound ports: not exposed on `ISshSession`; `ForwardingManager` is internal and reports only via diagnostics. Needs a new Core/Ssh `IConnectionInfoSnapshot` contract in a separate increment; do NOT parse log lines.
- Font shaping / ligatures / weight variants: baseline `SKFont` only.
- Short alias for `--no-tabs`: user requires long-only.
- Theme redesign, docking, multi-pane: architecture scope exclusion.

## Fonts (0.1.39)
- Fixedsys Excelsior 3.01 is bundled. Licensing verified: public domain, with a CC0
  dedication for jurisdictions that do not recognise public-domain releases; original author
  Darien Valentine, current upstream `github.com/kika/fixedsys` (the original
  `fixedsysexcelsior.com` is defunct). Attribution/license text:
  `src/CsSshClient.Desktop/Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`.
- Remaining font gaps: FSE is a bitmap-derived outline face designed for a 16 px cell
  (12 pt @96 dpi). Other sizes are scaled by Skia and are not pixel-exact; there is no
  per-glyph pixel snapping and no size-restricted combo entry.
- The tab-strip diagnostics glyph (`⚕`) still resolves through the platform emoji font and
  renders as a colour glyph; cosmetic, not part of 0.1.39.

## Environment note (0.1.36 T1)
- `dotnet test CsSshClient.slnx --no-build` reports 12 pre-existing failures in `FuzzCrashRegressionTests`: all replay artifacts under `tools/fuzz-findings/terminal/` are gitignored (`.gitignore:490`) and absent from this checkout. Unrelated to T1 changes. Focused Core (148/148) and Desktop (95/95) suites pass; restore/generate the artifact files before using the full-suite count as a gate.
- Local tags stop at `v0.1.29` despite `docs/changelog.md` claiming `v0.1.35 -> 36dd837`; verify before relying on tag-derived metadata. `v0.1.36` is created at the final T6 commit; earlier claimed tags need separate backfill.
- Full-suite headless Avalonia tests are flaky when assemblies run in parallel: one `DiagnosticsViewModelTests.Clear_EmptiesBufferAndPending` cleanup failure (`Dispatcher` thread affinity) seen once on 2026-11-30, clean on immediate re-run (757/757 excluding the 12 missing fuzz artifacts). Not introduced by 0.1.36.
