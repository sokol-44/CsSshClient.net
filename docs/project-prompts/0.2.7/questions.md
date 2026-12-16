# 0.2.7 Questions - Linux test parity, cross-platform reliability & 0.2.6 Linux validation

Source: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/research/questions-index.md` (qA-qE) and `../0.2.6/questions.md` (Q5 carry-over).
Status: **qA-qE RESOLVED** (research answers present). Implementation/validation remains open.

## qA. Glyph buffer drift / terminal text correctness (RESOLVED - research)
Source: work-item qA (`... PREEMPn` on Linux; `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` skipped).
1. What causes terminal buffer text mismatch on Linux but not Windows (font fallback/metrics, grapheme width, locale/encoding, line ending, PTY output differences, timing)?
2. How to make glyph-render regression tests deterministic across Linux/Windows (font bundling, fixed metrics, seeded text, no host-dependent banner)?
3. What byte/hex diagnostics to capture on mismatch (cell dump, codepoints, widths, scrollback, cursor)?
4. How to isolate Avalonia headless + Skia text rendering differences from terminal-engine parsing differences?
5. Best practice for golden/snapshot tests in Avalonia/Skia across OS/font stacks (tolerance, per-OS baselines, font pinning)?

## qB. SSH.NET cancellation / timeout semantics (RESOLVED - research)
Source: work-item qB (SSH.NET 2026.0.1; cancel-mid-handshake flake class).
1. Exact cancellation/timeout semantics for connect, KEX, auth, shell open, data reads; which operations observe `CancellationToken`?
2. Recommended patterns when library ignores cancellation during KEX/handshake (timeout bounding, dispose-on-cancel, abandoned-connect risks)?
3. How to write non-flaky "cancel mid handshake aborts cleanly" tests across OS/CI/load?
4. Newer SSH.NET versions/fixes relevant to cancellation/KEX wait behavior?

## qC. Cross-platform agent/socket behavior (RESOLVED - research)
Source: work-item qC.
1. How to structure named-pipe/Unix-domain-socket agent tests to be OS-aware but meaningful?
2. Windows named pipe busy/connect semantics vs Unix domain sockets relevant to agent clients?
3. How to detect/skip platform-specific preconditions (no ssh-agent, no AF_UNIX, no GUI confirmation)?

## qD. Linux/macOS runtime reliability (RESOLVED - research)
Source: work-item qD.
1. Common Avalonia/.NET 10 Linux runtime issues for terminal apps (fontconfig, Skia native deps, OpenGL/framebuffer, X11/Wayland, DBus clipboard)?
2. Packaging/runtime validation matrix for win-x64/linux-x64/linux-arm64/osx-x64/osx-arm64?
3. How to run smoke tests on Linux rig and WSL without making them CI gates?
4. Environment diagnostics to collect for flaky Linux tests (locale, fonts, dotnet version, kernel, tty/PTY behavior)?

## qE. Test strategy (RESOLVED - research)
Source: work-item qE.
1. Which tests should be hard gates vs manual/rig-only vs skipped-by-platform with justification?
2. How to prevent "green because skipped" from hiding regressions (skip reporting, issue links, expiry)?
3. Good Linux test-parity checklist for this repo's test categories (Core, Ssh, Desktop/Avalonia, RigProbe, fuzz)?

## Q6. 0.2.6 Linux-untested carry-over (OPEN - validation)
Source: `../0.2.6/questions.md` Q5 / answers.md Q5.
- 0.2.6 decided: code-path support + unit tests + Windows verification = done for 0.2.6; no Linux CI/manual smoke required before tag.
- Mandatory now (implemented, not Linux-tested): XDG paths, SIGUSR1, `0600/0700`, createdump env readiness text only.
- 0.2.7 question: which of these are validated on Debian rig (`pwshdotnet@192.168.0.12`) and what evidence is captured? Any gaps become explicit follow-up tasks (not silent).

## Q7. Glyph drift ownership boundary (RESOLVED - default accepted)
- qA points to both XtermSharp.Net engine/control behavior and CsSshClient.Desktop test harness.
- Decision: use default split. XtermSharp.Net 0.2.5 owns engine/reflow/render invariants and deterministic engine/control tests; CsSshClient.net 0.2.7 owns Desktop harness/rig evidence/skip-governance and dependency bump/unskip. If a fix is required in XtermSharp.Net terminal control/engine, land it in XtermSharp.Net 0.2.5 first and bump/pin CsSshClient.net dependency as needed.
