# 0.2.36 - Implementation questions / choices

## D1. Version number for this version

- Context: committed `0.2.35` (`16b6df6`, tag `v0.2.35`) is the baseline; user asked for a new version for the session's changes.
- Options: `0.2.36` (next patch) / `0.3.0` (minor).
- Recommendation/impact: patch bump keeps dev-tooling changes in line with recent 0.2.x tooling releases.
- [x] Use `0.2.36`.

Comment/Reason: Consistent with prior single-version tooling releases (0.2.34, 0.2.35) and no product API/behavior changes.

## D2. `tools/glyph-audit.ps1` handling

- Context: `tools/dev-lib/glyph-audit.ps1` already exists and implements `Invoke-DevGlyphAudit`; `glyph-audit` is already listed in `$devCommands` and dispatched by `dev.ps1`. `tools/glyph-audit.ps1` is a legacy standalone duplicate from 0.2.8; `docs/development/dev-commands.md` still incorrectly says it is not wired into `dev.ps1`.
- Options:
  - A. Retire the legacy `tools/glyph-audit.ps1` duplicate; keep `tools/dev-lib/glyph-audit.ps1` as the single implementation and update active docs/help.
  - B. Overwrite `tools/dev-lib/glyph-audit.ps1` with the legacy standalone script body.
- Recommendation/impact: A avoids regressing working `dev.ps1` parameter handling (`-Config`, `-Filter`, `-List`, friendly errors) and avoids dot-sourcing a script with its own `param()` block.
- [x] Option A.

Comment/Reason: The dev-lib module is already the tool in `dev.ps1`; the standalone script is redundant and would break dispatcher conventions if copied verbatim.

## D3. Relocating `quality-report.ps1` and `check-skipped-tests.ps1`

- Context: both scripts live directly in `tools/`, while the developer-command convention places command modules in `tools/dev-lib/` and data/config in `tools/`. User asked to move them if needed and make them tools in `dev.ps1`.
- Options:
  - A. Move both into `tools/dev-lib/` as `Invoke-DevQualityReport` / `Invoke-DevCheckSkippedTests`, add `-Path`/`-CcnThreshold`/`-LengthThreshold` and `-TrxPath`/`-AllowlistPath` support to `dev.ps1` + `_common.ps1` validation, and update active docs + `justfile`.
  - B. Keep them in `tools/` and have dev-lib wrappers call them as child `pwsh` processes.
- Recommendation/impact: A keeps one implementation per tool in the expected directory, avoids extra process overhead, and preserves switches. Must repoint `check-skipped-tests` default allowlist from `$PSScriptRoot/skip-allowlist.json` to `tools/skip-allowlist.json`.
- [x] Option A.

Comment/Reason: Matches the existing `tools/dev.ps1` + `tools/dev-lib/<command>.ps1` architecture; `tools/skip-allowlist.json` stays as data in `tools/`.

## D4. Sorting tools by name in `dev.ps1` help

- Context: `$devCommands`, the fallback catalog line in `dev.ps1`, and the `Commands:` line/table in `docs/development/dev-commands.md` are currently in historical (unsorted) order.
- Options:
  - A. Sort `$devCommands` alphabetically by name and make fallback help derive from `$devCommands -join ' '`; sort the `Commands:` line, command table, and `### <command>` help sections in `dev-commands.md`.
  - B. Sort only the displayed help text, leaving `$devCommands` and docs unsorted.
- Recommendation/impact: A gives a single sorted source of truth; dispatcher is a keyed `switch`, so ordering has no behavioral impact. Include the three consolidated tools (`check-skipped-tests`, `glyph-audit`, `quality-report`) in the sorted catalog.
- [x] Option A.

Comment/Reason: One canonical sorted command catalog avoids drift between `dev.ps1` help and `docs/development/dev-commands.md`.

## D5. Gate severity for moved tools

- Context: `quality-report.ps1` is report-first (lizard/jscpd may be absent on a host); `check-skipped-tests.ps1` fails on untracked/expired/invalid skips by design.
- Options:
  - A. Preserve behavior exactly: `quality-report` report-first (optional tools absent => reported, not failure); `check-skipped-tests` fail on policy violations.
  - B. Wire both into `dev.ps1 check` as mandatory gates.
- Recommendation/impact: per user decision, wire both into `dev.ps1 check`, with soft-fail semantics when optional tools or TRX inputs are unavailable.
- [x] Option B. But soft fail if tools are not available.

Comment/Reason: `check` invokes `quality-report` and `check-skipped-tests` as steps; missing lizard/jscpd or absent TRX artifacts are reported as SKIP (exit 0), while real findings/policy violations still fail the gate.
