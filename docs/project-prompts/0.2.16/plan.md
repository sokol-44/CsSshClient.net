# Plan - 0.2.16 Upgrade XtermSharp.Net 0.2.19 + font picker + About metadata

## Source / scope

- Source: user request (2026-12-22), `docs/project-prompts/0.2.16-upgrade-xtermsharp-0.2.19-font-picker-about-metadata.md`.
- Scope: this version only (XtermSharp.Net.Avalonia 0.2.19 upgrade + font selection UX Option B + About/Information component metadata). No unrelated fixes/features.

## Goals

- Upgrade terminal dependency to XtermSharp.Net 0.2.19 (published complete NuGet set).
- Make font selection explicit and safe: universal pack default, system-font picker, no local font storage, no silent missing-font fallback.
- Expose useful font/component metadata in UI (font status tooltip, About component details).

## Tasks

### T1 - Dependency bump and compatibility
- Bump `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj` `XtermSharp.Net.Avalonia` from `[0.2.9]` to `[0.2.19]`.
- Restore/build; fix only compile/API compatibility issues caused by the bump.
- Confirm transitive XtermSharp packages resolve to 0.2.19.

### T2 - Font model / validation (Option B)
- Add font option model (display name, actual font family value/sentinel, status, tooltip/details).
- Default: `Universal (based on DejaVu/Noto)` (mapped deterministically to universal pack selection expected by XtermSharp).
- System fonts: enumerate installed system font families (name-only), sorted; no font file copy.
- Legacy values: keep value visible/selectable when installed; mark missing when not installed.
- Missing/unresolvable selected non-universal font: status `(!)`, tooltip, and block Connect (validation error). No auto-substitution.
- Universal: status `(i)`, tooltip/details sourced from `XtermSharp.Net.Fonts.Universal.LibraryInfo.Get()` (including Fonts metadata).

### T3 - Font picker UI
- Update Quick Connect font control to support universal + system fonts (PuTTY-like selection).
- Show status icon `(i)` / `(!)` near selected font and bind tooltip.
- Preserve form behavior; keep profile persistence storing font family name/sentinel only.

### T4 - About/Information popup component metadata
- Redesign About window: top generic app info, bottom component details/links.
- Add component metadata model (CsSshClient.net + XtermSharp.Net/Skia/Avalonia/Fonts.Universal + SSH.NET + Avalonia + SkiaSharp).
- Use `LibraryInfo.Get()` from XtermSharp packages where available; add CsSshClient.net local `LibraryInfo`-style metadata from assembly/build info.
- Show details view (selected component details panel/dialog/inline) including version/license/url/commit/framework and Fonts.Universal font-pack metadata.

### T5 - Tests and verification
- Unit tests for font resolution/validation (universal, installed system font, missing legacy font, missing system font blocks connect).
- Unit tests for component metadata mapping (at least CsSshClient/XtermSharp metadata fields present).
- Run required verification commands and manual smoke.

### T6 - Version/docs/tag
- Update version/changelog/docs as needed.
- Final green verification.
- Tag `v0.2.16` on last task commit (per repo discipline).

## Verification

- `dotnet build CsSshClient.slnx -c Debug`
- `dotnet test CsSshClient.slnx -c Debug --no-build`
- `dotnet format CsSshClient.slnx --verify-no-changes` (record if not runnable)

## Risks / notes

- XtermSharp 0.2.10+ already maps legacy names to universal in `FontCatalog.ResolveConfiguration`; CsSshClient must override this UX by explicit missing-font validation before connect.
- System font enumeration API must work on Windows/Linux/macOS target runtime (Avalonia/Skia font manager); verify on Windows first.
- Do not expose secrets in metadata/about UI; only public build/package metadata.
