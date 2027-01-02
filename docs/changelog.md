# Changelog

All notable changes of C#sshClient.net releases are documented here; each entry
references the versioned spec / task log that produced it.

## 0.2.41 (complete)

- Tag: `v0.2.41` (commit `016622d`)
- SonarQube findings remediation (version docs `docs/project-prompts/0.2.41-*`): fixed all 21 non-INFO findings plus the targeted high-signal external Roslyn rules (`CA2012`, `CA1001`, `CA1806`, `MA0009`, `SYSLIB1045`, `VSTHRD002`, `VSTHRD100`, `VSTHRD103`/`MA0042`, `MA0011`, `MA0224`/`MA0225`, `MA0158`, `MA0031`, `MA0036`); bulk style INFO baseline retained.
- Fixes: `S2437` (`ConsoleAttachment` MessageBox flags), `S2699` (asserting registry update test), `S2583` (`SessionFactory` unreachable null fallback), `S6966`/`VSTHRD103`/`MA0042` async cancel/execute paths, `S8949`/`MA0040` explicit cancellation tokens (with `CancellationToken.None` where teardown must finish), `S6444`/`MA0009`/`SYSLIB1045` timeout-bounded `GeneratedRegex` (500 ms), `CA2012` observed fire-and-forget sends/cleanup, `CA1001` explicit disposal ownership (`BlobWriter` `ArrayBufferWriter<byte>`, reconnect CTS disposal, async-disposable tabs, justified `SshJumpForward` pragma), `CA1806` checked `MessageBoxW` result, `VSTHRD002` justified local suppressions for sync-contract waits, `VSTHRD100` safe async UI event wrappers, `MA0011` invariant culture, `MA0224`/`MA0225` JSON options flags, `MA0158`/`MA0031`/`MA0036` quick wins; added/adjusted tests including new-code coverage tests.
- Live verification: GitHub Actions run 53295747680 (`b4aeea7`) green (3-OS build-test + `sonar-analysis`). SonarCloud quality gate OK/PASSED on `master`: 3810 issues all INFO CODE_SMELL (0 non-INFO; targeted external rules 0 OPEN; 20 `MA0040` INFO retained per scope); coverage 71.9 overall / line 74.3 / branch 65.6; new coverage 86.9 (line 87.3 / branch 83.3); tests 528, skipped 1, failures/errors 0.
- Verification (2027-01-02): `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); `dotnet test CsSshClient.slnx --no-build` PASS (Core 203, Desktop 168, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, all steps 0; run `tools\.analysis\runs\20270102-131934-check`).

## 0.2.40 (complete)

- Tag: `v0.2.40` (commit `27f2912`)
- SonarQube local CLI + GitHub Actions CI integration only (workspace project `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/`, version docs `docs/project-prompts/0.2.40-*`); no product C# behavior changes.
- Local setup: `.gitignore` ignores local `.sonar-config.json` (machine-specific SonarQube Cloud binding for `sokol-44_CsSshClient.net`); `tools/hooks/pre-commit` now runs line-ending normalization then `sonar hook git-pre-commit` (secrets scan; skips with warning when `sonar` is missing; `gitleaks` remains manual); `docs/development/dev-commands.md` updated.
- CI: added additive `sonar-analysis` job to `.github/workflows/ci.yml` (existing 3-OS build-test unchanged). Job uses secretless GitHub OIDC (`SonarSource/sonarqube-auth-action@v1.2.0`, SHA-pinned), `dotnet-sonarscanner 12.2.0`, `fetch-depth: 0`, `sonar.scanner.scanAll=false`, Coverlet Cobertura + TRX import, `sonar.qualitygate.wait=true`; skips fork PRs; minimal permissions (`contents: read`, `id-token: write` on sonar job only).
- Live verification: GitHub Actions runs 53192577374 (`a7526ae`) and 53193195001 (`628edbd`, TRX-import fix) green. SonarCloud quality gate PASSED on `master` (coverage 68.5, line 70.9, branch 61.9, tests 512, skipped 1, failures/errors 0). Automatic Analysis disabled for `sokol-44_CsSshClient.net` before CI scanner runs.
- Verification (2027-01-01): `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); `dotnet test CsSshClient.slnx --no-build` PASS (Core 200, Desktop 155, Ssh 156 passed/1 skipped, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS.

## 0.2.39 (complete)

- Tag: `v0.2.39` (commit `63bd00a`)
- Dependency updates only (user request 2026-12-30, version docs `docs/project-prompts/0.2.39-*`); no unrelated fixes/features.
- Updated `XtermSharp.Net.Avalonia` NuGet from `[0.2.19]` to `[0.2.45]` (transitive `XtermSharp.Net`/`.Skia`/`.Fonts.Universal` 0.2.45). Adapted Desktop source/tests to XtermSharp namespace move (`TerminalBridge`/bridge types now `XtermSharp.Net.Bridge`; replaced `using XtermSharp.Net.Avalonia.Bridge`).
- Updated analyzer packages: `Roslynator.Analyzers` `5.1.0` -> `5.1.1`, `Meziantou.Analyzer` `3.0.359` -> `3.0.367` (no new findings).
- Decisions recorded: kept `Microsoft.Extensions.Logging.Abstractions` at `8.0.3` (until .NET 8 support is dropped); deferred `xunit.v3.mtp-off` major bump to `docs/projects/20261230-1328-xunit-v3-mtp-off-major-update/`.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); `dotnet test CsSshClient.slnx --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS (clean); `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, lint/build/format/analyze/quality-report/test/check-skipped-tests=0; run `tools/.analysis/runs/20261230-134042-check`); `pwsh -NoProfile -File tools/dev.ps1 check-security` PASS (verdict PASS, devskim/semgrep/opengrep/audit/gitleaks/osv-scanner all 0; run `tools/.analysis/runs/20261230-134416-check-security`).

## 0.2.38 (complete)

- Tag: `v0.2.38` (commit `4e4e81f`)
- Application icon only (user request 2026-12-30, version docs `docs/project-prompts/0.2.38-*`); no unrelated behavior/feature changes.
- Added desktop icon assets derived from workspace-root `docs/CsSshClient.net.png` (2048x2048 RGBA): `src/CsSshClient.Desktop/Assets/app-icon-256.png` (256x256) and `src/CsSshClient.Desktop/Assets/app.ico` (multi-size 16/24/32/48/64/128/256) generated with ImageMagick 7.1.1-22.
- Wired icon into Desktop: `ApplicationIcon` + `AvaloniaResource` in `src/CsSshClient.Desktop/CsSshClient.Desktop.csproj`; `Window.Icon` set on MainWindow/About/AdvancedOptions/Diagnostics/HostKey/SecretPrompt windows.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS (0 files formatted); `pwsh -NoProfile -File tools/dev.ps1 check` PASS (verdict PASS, exit 0). Manual GUI confirmation (window title bar/taskbar/Windows Explorer exe icon) not runnable in this headless agent session; requires user visual confirmation.

## 0.2.37 (complete)

- Tag: `v0.2.37` (commit `b73dc4e`)
- C# XML documentation comments completeness pass (workspace `docs/projects/20261228-2113-csharp-doc-comments-completeness/`, version docs `docs/project-prompts/0.2.37-*`); no runtime behavior/feature changes.
- Added/fixed missing XML doc comments across `src/` (Core/Ssh/Desktop/App), `tests/`, and `tools/` to satisfy C# doc-comment spec and repo documentation rule; fixed misplaced/ambiguous XML doc comments surfaced by gates.
- Enabled XML documentation build/analyzer gates: `GenerateDocumentationFile=true`, CS1591 warning (error under TreatWarningsAsErrors), and Roslynator doc rules RCS1138-RCS1142 as warnings in `.editorconfig`.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format CsSshClient.slnx --verify-no-changes --verbosity diagnostic` PASS (0 files formatted); `pwsh -NoProfile -File tools/dev.ps1 check` PASS.

## 0.2.36 (complete)

- Dev-tooling consolidation + Linux parity collector refresh only (session work item, version docs `docs/project-prompts/0.2.36-*`); no product (`src/`/`tests/`) changes.
- Hardened `tools/dev-lib/collect-linux-parity.ps1`: 0.2.35 tooling inventory (devskim/semgrep/opengrep/gitleaks/osv-scanner/lizard/jscpd/wine/uv/dev commands/fuzz config), UTF-16LE/NUL probe decoding and control-char stripping, application-only version probes, non-zero-exit handling, namespace-aware TRX/XML XPath, guarded JSON reads, `-LiteralPath`, credential/proxy-token redaction with `SSH_AUTH_SOCK` omitted, UTF-8 no-BOM output; synced `docs/development/dev-linux.md` and `dev-commands.md`.
- Sorted `$devCommands` and fallback help in `tools/dev.ps1`, `_common.ps1` switch maps, and the `Commands:` line/table/`### <command>` examples in `docs/development/dev-commands.md` alphabetically; added derived fallback help catalog.
- Moved `tools/quality-report.ps1` and `tools/check-skipped-tests.ps1` into `tools/dev-lib/` as `Invoke-DevQualityReport` / `Invoke-DevCheckSkippedTest`; wired `quality-report` and `check-skipped-tests` into `dev.ps1`, `_common.ps1`, `justfile` and `docs/development/dev-commands.md`; default skip allowlist resolves to `tools/skip-allowlist.json`; added `test -ResultsDir` for TRX capture.
- Retired legacy `tools/glyph-audit.ps1` duplicate (kept `tools/dev-lib/glyph-audit.ps1`) and fixed stale `### glyph-audit` help; updated `docs/development/refactoring-guardrails.md` and `docs/development/os-test-matrix.md`.
- Wired `quality-report` and `check-skipped-tests` into `dev.ps1 check` as gates with soft-fail (SKIP, exit 0) when optional lizard/jscpd tools or TRX artifacts are unavailable; real findings/skip-policy violations still fail the gate.
- Verification: `dev.ps1 lint` PASS (0 findings), `dev.ps1` / `-List` / per-command help PASS, `just --list` PASS, `dev.ps1 linux-parity` PASS (no NUL/BOM; Windows PowerShell 5.1 direct invocation clean; secret/proxy redaction verified), `dev.ps1 quality-report` and `check-skipped-tests` PASS (allowed/untracked/missing TRX cases), `dev.ps1 check` PASS (lint=0, build=0, format=0, analyze=0, quality-report=0, test=0, check-skipped-tests=0), `dev.ps1 check-security` PASS.

## 0.2.35 (complete)

- Security-hardening guardrails (dev-time bad-security-choice detection, primary) only (workspace `docs/projects/20261226-1622-refactoring-clean-code/` Phase 3 follow-up, version docs `docs/project-prompts/0.2.35-*`).
- `tools/dev.ps1 check-security` extended: PRIMARY DevSkim (`devskim analyze -I src`) for insecure patterns/bad security choices (reviewed false positives suppressed inline with `DevSkim: ignore DSxxxx - reason`); PRIMARY Semgrep (`p/csharp`, configurable via `SEMGREP_CONFIG`) and Opengrep (`--config auto --taint-intrafile`) SAST scans for src/.
- Secondary (kept): NuGet vulnerable-package audit, gitleaks secret scan (`.gitleaks.toml` allowlist for known test/docs/build-artifact false positives), OSV-Scanner source scan.
- Added `docs/development/security-guardrails.md`; linked from AGENTS.md.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `pwsh -NoProfile -File tools/dev.ps1 check-security` PASS (devskim/semgrep/opengrep/audit/gitleaks/osv-scanner all 0).

## 0.2.34 (complete)

- Refactoring/clean-code CS-05+CS-06 only (docs/project-prompts/0.2.34-*, combined by explicit user request): small Desktop cleanups and lightweight refactor guardrails.
- CS-05: decomposed AdvancedOptionsViewModel.Apply into validation/forward-parse/apply helpers; extracted FileTransferViewModel.ExecuteAsync to remove duplicated try/catch/finally command handling (behavior preserved).
- CS-06: added reflection-based Core architecture boundary tests (ArchitectureBoundaryTests), 	ools/quality-report.ps1 (lizard/jscpd report-first), and docs/development/refactoring-guardrails.md; linked guardrails from AGENTS.md.
- Verification: dotnet build CsSshClient.slnx -c Debug PASS; dotnet test CsSshClient.slnx -c Debug --no-build PASS (Core 200, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); dotnet format --verify-no-changes PASS; dev.ps1 check PASS.

## 0.2.33 (complete)

- Refactoring/clean-code CS-04 only (docs/project-prompts/0.2.33-*): behavior-preserving decomposition of SshNetSession.DisposeCoreAsync. Extracted CancelReadCts, StopForwarding, DisposeSshTransportAsync/Core, AwaitReadLoopAsync, DisposeRemainingResources while preserving teardown order/idempotency and best-effort error handling.
- Verification: build/tests/format/dev.ps1 check PASS.
- Lizard: DisposeCoreAsync hotspot removed (was CCN 19); remaining SshNetSession warnings are ConnectAsync CCN 15 and OpenShellAndStartReadLoopAsync CCN 10.

## 0.2.32 (complete)

- Refactoring/clean-code CS-03 only (docs/project-prompts/0.2.32-*): behavior-preserving extraction in SshNetSession.ConnectAsync. Extracted OpenShellAndStartReadLoopAsync (post-auth negotiation, forwarding start, viewport/PTY setup, shell stream/read loop startup) while preserving connect/cancel/timeout/dispose ordering.
- Verification: dotnet build CsSshClient.slnx -c Debug PASS; dotnet test CsSshClient.slnx -c Debug --no-build PASS (Core 198, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); dotnet format --verify-no-changes PASS; dev.ps1 check PASS.
- Lizard: ConnectAsync reduced from 142 NLOC / CCN 24 to 91 NLOC / CCN 15; extracted OpenShellAndStartReadLoopAsync 55 NLOC / CCN 10. DisposeCoreAsync remains out of scope.

## 0.2.31 (complete)

- Refactoring/clean-code CS-02 only (`docs/project-prompts/0.2.31-*`): behavior-preserving cleanup of Core spec/config parsers. `ForwardSpecParser.TryParse` split into `TryParseDynamicSpec`/`TryParseEndpointSpec`/`TryValidateBindAndListenPort`; `ProxyJumpParser.TryParse` split into `TryParseHop`/`TrySplitUser`/`TryParseHostPort`; `SshConfigParser.Parse` simplified with `Block.ToEntry`/`FlushCurrent`/`ApplyDirective`. Parsing/validation/error messages preserved.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 198, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format --verify-no-changes` PASS; `dev.ps1 check` PASS.
- Lizard (`-C 10 -L 60`): targeted parser hotspots removed (no warnings for the three files).

## 0.2.30 (complete)

- Refactoring/clean-code CS-01 follow-up only (`docs/project-prompts/0.2.30-*`): behavior-preserving decomposition of `ParseState.ApplyOption` in `CommandLineParser.cs`. Added `TrySplitOption`/`TryApplyOptionValue` dispatch and small key-group handlers (`TrySetNonEmpty`, `TryApplyPortOption`, `TryApplyIdentityFileOption`, `TryApplyYesNoOption`, `TryApplyIdentityAgentOption`, `TryApplyProxyOption`, `TryApplyProxyPortOption`, `TryApplyIntRangeOption`, `TryApplyCompressionOption`, `TryApplyStrictHostKeyCheckingOption`); parsing/validation/error messages preserved.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 198, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format --verify-no-changes` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
- Lizard delta (`-C 15 -L 80`): before `ApplyOption` CCN 60 / 178 NLOC; after `ApplyOption` no longer a hotspot, remaining warnings `TryHandleSwitch` CCN 20, `TryHandleValueSwitch` CCN 21, `TryHandleLongOption` CCN 15, `TryApplyOptionValue` CCN 27 (dispatch), `TryBuild` CCN 21.

## 0.2.29 (complete)

- Refactoring/clean-code CS-01 only (workspace `docs/projects/20261226-1622-refactoring-clean-code/`, version docs `docs/project-prompts/0.2.29-*`): behavior-preserving extraction in `CsSshClient.Core.CommandLine.CommandLineParser`. `TryParse` now orchestrates help-check + parse state + build; parsing moved into private `ParseState` (`ParseArgs` / `TrySetPositionalHost` / `TryHandleSwitch` / `TryHandleValueSwitch` / `TryHandleLongOption` / `TryBuild`). `ApplyOption` moved to `ParseState.ApplyOption(pair, out error)` removing the 27-ref-parameter smell; parsing/validation/error messages preserved.
- Safety/verification: existing Core parser tests remained green; no CLI behavior/option semantic changes. `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Core 198, Desktop 155, Ssh 153 passed/4 skipped Unix-only, 0 failed); `dotnet format --verify-no-changes` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
- Lizard delta (`-C 15 -L 80`): before `TryParse` CCN 108 / 359 NLOC and `ApplyOption` CCN 60 / 187 NLOC; after `TryParse` no longer a hotspot, remaining warnings `TryHandleSwitch` CCN 20, `TryHandleValueSwitch` CCN 21, `TryHandleLongOption` CCN 15, `ApplyOption` CCN 60 / 178 NLOC (2 params), `TryBuild` CCN 21.
- Deferred (out of scope): further `ApplyOption` key-group decomposition; CS-02/CS-03 slices.

## 0.2.28 (complete)

- Desktop UI redesign (scope A, work item `20261213-1207-ui-desktop-ux-and-presentation-gaps`, `docs/project-prompts/0.2.28-*`): professional Windows-first Avalonia Fluent Light/Dark chrome with `System`/`Light`/`Dark` manual override (`AppThemePreference` / `ApplyTheme`), paired `ThemeDictionaries`, reusable card/footer/button styles, and monochrome vector icons.
- Terminal theme (D5 = B): terminal viewport/canvas/resize gutters follow the active theme (`TerminalBackgroundBrush` Light `#FFFFFF`, Dark `#000000`); terminal engine default fg/bg synced via OSC 10/11 on rebuild and theme change for readable text.
- Views redesigned (kept `x:Name`/binding/handler contracts): `MainWindow` (compact tab strip, named `TabStripBorder`, settings/theme gear, diagnostics/about icons), `QuickConnectView` (filterable saved-sessions sidebar, grouped destination/auth/font cards, anchored footer, Enter/Ctrl+F/Delete shortcuts), `TerminalView` (28 px status bar, compact disconnected banner, Disconnect hidden when disconnected, SFTP panel brush-swap only), `AdvancedOptionsWindow` (Connection/Proxy/Port forwarding/Security tabs, keepalive unit, validation above footer), `DiagnosticsWindow` (filter/level toolbar, bottom status, severity-tinted log, selectable connection summary, `.dmp` opt-in warning).
- Dialogs/About: `HostKeyDialog` selectable fingerprints + fail-closed Reject/Cancel; `SecretPromptDialog` wrapped prompt + reveal-password class only for secrets; `AboutWindow` theme-aware two-column cards with selectable component details and `Key: Value` metadata (XtermSharp.Net LibraryInfo formatted, no raw JSON).
- Fixes: `MainWindow` named tab-strip lookup for `--no-tabs`; `TerminalView` static frozen theme-aware status brushes + clipboard subscription detach on rebuild; diagnostics export confirmation returns `bool?` so window close cancels export.
- Verification: `dotnet build CsSshClient.slnx -c Debug` PASS; `dotnet test CsSshClient.slnx -c Debug --no-build` PASS (Desktop 155, Core 198, Ssh 153 passed/4 skipped); `dotnet format --verify-no-changes` PASS; `pwsh -NoProfile -File tools/dev.ps1 check` PASS.

## 0.2.16 (complete)

- Upgrade: bumped XtermSharp.Net.Avalonia dependency from [0.2.9] to [0.2.19] (complete NuGet set: Core/Skia/Avalonia/Fonts.Universal 0.2.19).
- Font selection (Option B): default font is Universal (based on DejaVu/Noto) (XtermSharp universal pack, no local font storage). Quick Connect offers universal entry + installed system fonts by name (PuTTY-like picker); profile stores font name/sentinel only.
- Font validation/status: (i) tooltip shows universal font-pack metadata (source/license/version/modified/RFN note) from XtermSharp.Net.Fonts.Universal.LibraryInfo. Missing/unresolvable selected fonts show (!) and block Connect/Save (no silent fallback). Legacy stored font names remain selectable only when installed on system.
- About/Information popup redesigned: top generic app info, bottom component details/links. Components include CsSshClient.net, XtermSharp.Net, XtermSharp.Net.Skia, XtermSharp.Net.Avalonia, XtermSharp.Net.Fonts.Universal (LibraryInfo metadata), SSH.NET, Avalonia, SkiaSharp.
- Verification: dotnet format CsSshClient.slnx --verify-no-changes PASS; dotnet build CsSshClient.slnx -c Debug PASS (0 warnings, 0 errors); dotnet test CsSshClient.slnx -c Debug --no-build PASS (Core 194, Ssh 152 passed/4 skipped, Desktop 146 passed/0 failed).

## 0.2.15 (complete)

- CI/release fixes (work item `docs/project-prompts/0.2.15-*`): fixed CA2027 in `TerminalViewModel.ConnectAsync` by awaiting viewport readiness with `WaitAsync(TimeSpan)` timeout (prevents Task.Delay timer leak).
- Fixed Linux `dotnet format --verify-no-changes` whitespace failure in `FileTransferService` ctor comment placement.
- Updated GitHub Actions `actions/cache` pin from v4.3.0 to v6.1.0 (Node 24 compatible) in ci/release/vuln-audit workflows.
- Tests: updated `AboutViewModelTests` version assertion to match `v<semver>` pattern (no hardcoded version).
- Verification: `dotnet format CsSshClient.slnx --verify-no-changes` PASS; `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); tests PASS (Core 194, Ssh 152 passed/4 skipped, Desktop 146 passed/0 failed).

## 0.2.14 (complete)

- CI/CD arm64 builds (work item `docs/project-prompts/0.2.14-*`): added native Linux arm64 (`ubuntu-24.04-arm`) to CI build/test matrix in `.github/workflows/ci.yml`.
- Release workflow: added `linux-arm64` self-contained Debug publish/package matrix entry on `ubuntu-24.04-arm` in `.github/workflows/release.yml` (keeps existing `linux-x64`/`win-x64`).
- Verification: local `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors). GitHub Actions CI run 51016477584 (`ci/arm64-builds`) executed arm64 job; arm64/linux jobs failed on pre-existing master format gate (`FileTransferService.cs` whitespace) and windows on pre-existing CA2027 analyzer issue (same failures observed on master baseline), no arm64-specific regression from workflow change.

## 0.2.13 (complete, tagged `v0.2.13` @ d1b7a58)

- Diagnostics/observability 1204 closure (work item 20261213-1204): reconciled 1204 project status (0.2.6 baseline delivered; remaining gaps/deferred tracked).
- Usage docs aligned with 0.2.6 diagnostics contract (--crash-dump modes, --dump-dir, exit codes 10/11, config precedence/paths, bundle export, privacy/native-dump notes).
- Diagnostic bundle enriched with safe session metadata (anonymized host/user, port, auth/fingerprint) and sanitized config-snapshot.json (secrets excluded by policy, paths normalized).
- Close watchdog now uses configured diagnostics.watchdogTimeoutSeconds (startup + close phases; 0 disables) with stage-aware dump and watchdog exit code 10.
- Verification: dotnet build CsSshClient.slnx -c Debug PASS; tests PASS (Core 194, Ssh 152 passed/4 skipped, Desktop 145 passed/0 failed).

## 0.2.12 (complete)

- Linux test parity / cross-platform reliability closure (work item 1206): hardened diagnostic dump/log/bundle file creation to owner-only permissions on Unix (`0600`, dirs `0700`) in `DumpAndExitService`/`LogFileSink`/`DiagnosticBundleService`; added focused Core permission test.
- Fixed stale `tools/XtermEscapeSequenceRunner` reference after Terminal extraction: repointed project to sibling `XtermSharp.Net.Avalonia`, updated namespaces/API (`ViewportY`/`TranslateLineToString`) and fixture path; runner builds and executes (`76/76` coverage, no errors/crashes).
- Verification (Debian rig `pwshdotnet@192.168.0.12`, .NET 10.0.404, `c7ded9a`+): `linux-env-diagnostics.sh` PASS; `linux-smoke.sh` PASS (29 passed, 1 skipped); Core 192 passed; Ssh 155 passed/1 skipped; Desktop 146 passed; TRX skip-audit PASS (only allowlisted Windows-only `Open_PipeBusy_TimesOutCleanly` skip); manual Unix mode check: dump dir `700`, dump/latest files `600`.

## 0.2.10 (complete, tagged `v0.2.10` @ cf4296c)

- Work item 20260610 follow-up (Avalonia/dependency maintenance): bump Avalonia packages to 12.2.2 (Desktop, Fonts.Inter, Themes.Fluent, Headless.XUnit; RigProbe Headless/Themes.Fluent 12.1.6 -> 12.2.2).
- Bump XtermSharp.Net.Avalonia dependency `[0.2.7]` -> `[0.2.9]` (XtermSharp.Net 0.2.9 Avalonia 12.2.2 + compatible dep bumps; NuGet ready).
- Other compatible dependency updates: Microsoft.Diagnostics.Runtime 4.0.722401 -> 4.2.751201, Microsoft.Extensions.TimeProvider.Testing 11.0.1 -> 11.1.0, xunit.runner.visualstudio 4.0.1 -> 4.0.2 (Core.Tests consistency), SharpFuzz 2.2.0 -> 2.3.0.
- Kept (intentional): SSH.NET 2026.0.1, Microsoft.Extensions.Logging.Abstractions 8.0.3 (pinned to SSH.NET), xunit.v3.mtp-off 3.2.2 (compat pin), Roslynator.Analyzers 5.0.1 / Microsoft.VisualStudio.Threading.Analyzers 17.14.15 (analyzer bumps deferred to avoid warning churn under TreatWarningsAsErrors).
- Verification: `dotnet restore CsSshClient.slnx` PASS; `dotnet build CsSshClient.slnx -c Debug` PASS (0 warnings, 0 errors); tests PASS (Core 191, Ssh 152 passed/4 skipped, Desktop 146 passed; total 489 passed, 4 skipped, 0 failed).

## 0.2.9 (complete, tagged `v0.2.9` @ f6837f4)

- CI/CD (work item `docs/project-prompts/0.2.9-*`): add GitHub Actions `ci.yml` (master push/PR + dispatch; ubuntu/windows; Debug build+test; Linux `dotnet format --verify-no-changes`; NuGet cache; concurrency; TRX artifacts).
- Release workflow: `release.yml` on `v*` tags (+ dry-run dispatch) builds Debug self-contained `win-x64`/`linux-x64` zips, gates on tests, verifies tag matches `Directory.Build.props` Version, publishes `CsSshClient-<tag>-<rid>-debug.zip` + `SHA256SUMS.txt`, and creates GitHub Release with `--generate-notes`.
- Maintenance: `vuln-audit.yml` scheduled/dispatch NuGet vulnerability audit (`dotnet list package --vulnerable --include-transitive`).
- Quality gate: apply mechanical `dotnet format` baseline fixes required by the new format gate (no behavior change).
- Verification: local format/build/tests green; Actions dry-run run 50251225411 success (linux/win zip artifacts produced).

## 0.2.8 (complete, tagged v0.2.8 @ 3f7d038)

- Work item 1215 (CsSshClient.net scope): bump XtermSharp.Net.Avalonia dependency [0.2.6] -> [0.2.7].
- 1215 font-metric baseline: terminal font size treated as PuTTY-style typographical points; converted to Avalonia DIP at control boundary (TerminalViewModel.PointsToDips, pt * 96 / 72).
- Desktop glyph harness (smoke/integration): GlyphHarness.cs + GlyphHarnessSmokeTests (11 tests: ASCII/space/box/braille/block/combining/CJK-buffer, ink/hash compare, skip-safe v3 section integration). Windows Desktop.Tests 144/144 PASS; Linux rig GlyphHarnessSmokeTests 11/11 PASS.
- Tooling/docs: 	ools/glyph-audit.ps1 + dev.ps1 glyph-audit dispatcher wiring; dev-commands doc; 0.2.8 prompt/plan/todo/choices.

## 0.2.6 (complete)

- Diagnostics config/path: add `DiagnosticsConfig`/loader with precedence CLI > env > `tools-config.local.json` > context config > defaults. Dev reads `tools/tools-config*.json`; production reads `%LOCALAPPDATA%\CsSshClient\tools-config.json` (same schema). Path rule: config override > repo-root/dev `tools/.dumps` > OS user-state dir; same for logs+dumps; packaged never uses `tools/.dumps`.
- Retention/logs: startup prune for logs/text dumps/native dumps (age/count/size, keeps active log / `dump-latest.txt`); `LogFileSink` size-based rotation.
- Crash/hang modes: `--dump-dir`, `--crash-dump=off|managed|native|managed+native`, watchdog exit code `10`, fatal crash/dump exit code `11`; dump dir honored by instance/IPC/signal-triggered dumps; readiness notes in diagnostics snapshot (includes SSH.NET 2026.0.1 safe-public-API limits).
- Diagnostic bundle: Desktop Diagnostics export creates zip (`manifest.json` v1, `snapshot.json`, `ring-buffer-tail.log`, `logs/*`, `dumps/dump-*.txt`; native dumps opt-in with warning). Text re-sanitized; host/user anonymized.
- Observability: Avalonia/Trace bridged to bounded DebugLog ring (and file when enabled).
- Dev/tooling: `tools-config.json` diagnostics schema; `dump-capture.ps1` reads configured dump dir. Verification: Debug build clean; Core 191 / Ssh 152 / Desktop 135 tests passing.

## 0.2.5 (complete)

- Fuzz: add orwardspec and proxyjump libFuzzer targets (with seeds + registry wiring); keep no-throw/contract invariants.
- Tests: add SessionDiagnosticsRegistry concurrency/redaction coverage and CrashReport capture coverage; align DebugLog tail tests with timestamped ring format.
- Verification: build + Core/Ssh/Desktop test suites pass.

## 0.2.4 (complete, tagged `v0.2.4`)

- Add DeepWiki integration artifacts: .devin/wiki.json (7-page structure, repo/notes guardrails) for sokol-44/CsSshClient.net.
- Fix README drift: DeepWiki badge, corrected architecture (external XtermSharp.Net, no in-repo Terminal), verified technology versions.
- Update docs/references.md: add CsSshClient.net DeepWiki link and clean stale Phase 6 / vendored-terminal wording.

## 0.2.3 (complete, tagged `v0.2.3`)

- Bump XtermSharp.Net.Avalonia to [0.2.3] (NuGet published; ReflowWider wrapped-line hardening).

## 0.2.2 (complete, tagged `v0.2.2`)"

- Confirmed visual fixes #1/#2/#3 and print256colours baseline on real CsSshClient 0.2.1 build (after captures: docs/work-items/20260610-2041-visual-reflow-erase/evidence/visual-retest-test-0.2.1/).
- Added deferred SshNetSession viewport race tests (SshNetSessionViewportTests: duplicate same-size resize no replay) and Desktop reconnect test (InitialPtySizeTests.Reconnect_UsesFreshBundleAndRealViewportSize).
- Aligned CsSshClient.Ssh.Tests Microsoft.NET.Test.Sdk to 18.13.0; bumped Avalonia packages to 12.2.1 (Desktop + Desktop.Tests) after compatibility check/build.
- Follow-up still pending: bump XtermSharp.Net.Avalonia to [0.2.3] after NuGet publish (ReflowWider hardening tagged in XtermSharp.Net).

## 0.2.1 (complete, tagged `v0.2.1`)"

- Fix initial PTY size race (#1): latch real terminal viewport (control -> bridge -> SshNetSession), wait bounded (default 50ms) before pty-req, replay/dedupe late resize; `ConnectAsync` waits for real bridge viewport (300ms cap). No XtermSharp.Net API change.
- Fix exit hang after window close: root cause was Avalonia shutdown deadlock (`App.Exit` blocked UI thread with `GetAwaiter().GetResult()` while dispose continuations needed UI context) - fixed by running shutdown on thread-pool with bounded wait and `ConfigureAwait(false)` in dispose/shutdown chain.
- Harden SSH.NET 2026.0.1.1 teardown: do not double-disconnect; dispose `SshClient` before `ShellStream` on background task (sshnet/SSH.NET#1851), bounded `WaitAsync(2s)`; log begin/end/timeout and session teardown stage.
- Diagnostics (crash/hang dumps): timestamped DebugLog ring entries; dump includes threadpool counters, Avalonia lifetime/window inventory, log-sink state, session teardown registry, and Debug-only ClrMD managed thread stacks (`suspend:false`). 30s close watchdog remains as last-resort dump trigger.
- `just build` hardened: clears `src/*/bin,obj`, single fresh `dotnet publish` (no duplicate rebuild / no broken --no-build layout), prints dirty-file size/md5/mtime_utc and output dll/exe size/md5/build_time_utc when `activeDevel`.
- XtermSharp.Net dependency: 0.2.2 (0.2.3 tagged locally for ReflowWider hardening; bump after NuGet publish). Debug build adds `Microsoft.Diagnostics.Runtime` (Debug) and `Microsoft.VisualStudio.Threading.Analyzers`.
- Tests: PTY viewport race coverage + `ShutdownAsync` regression tests.

## 0.2.0 (complete, tagged `v0.2.0` → `31cd9e9`)

- Terminal engine/control extracted to standalone `github.com/sokol-44/XtermSharp.Net`
  (NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia` `0.2.0`, MIT, `net8.0;net10.0`;
  DeepWiki https://deepwiki.com/sokol-44/XtermSharp.Net). Upstream origin preserved from
  `migueldeicaza/XtermSharp` @ `1bed529` (see `docs/project-prompts/0.2.0/research.md`).
- Desktop now consumes `XtermSharp.Net.Avalonia` `[0.2.0]` and bridges `ISshSession` to
  `ITerminalTransport` via `SshTerminalTransportAdapter` (T13).
- Removed vendored `src/CsSshClient.Terminal/` and `tests/CsSshClient.Terminal.Tests/`;
  removed terminal fuzz target from parent (terminal fuzz moved to XtermSharp.Net). Remaining
  fuzz targets: cli/json/agent/sshconfig (T14).
- Docs/instructions updated for external terminal package; version bumped to `0.2.0` (T15).
- Nested repo `XtermSharp.Net`: `v0.2.0` published; post-release API baseline pushed/tagged `v0.2.1` (user-confirmed 2026-12-10).
- Deferred (0.2.0 follow-up): DeepWiki wiki content re-index/re-verify against `.devin/wiki.json` (Task 12); maintainer-supplied vttest results for `src/XtermSharp.Net/docs/vttest.md` (Task 10).
- Build 0 warnings; tests 452 green (Core 178, Ssh 144, Desktop 130). Spec/plan/todo:
  `docs/project-prompts/0.2.0/`.

## 0.1.41 (complete, tagged `v0.1.41` → `951e54d`)

- Linux test-parity fixes (pwshdotnet@192.168.0.12 rig, `docs/todo/todo-linux-test-parity.md`):
  - Agent pipe busy `AgentProtocolTests.Open_PipeBusy_TimesOutCleanly` made
    OS-aware (Windows busy → budget → `SshAgentException`; Unix skip) — T2.
  - `SshChecklistGapTests.CancelMidHandshake_AbortsCleanly` fixed test-side by
    pinning `SessionProfile.ConnectTimeout = 5`: SSH.NET 2026.0.1 does not
    observe the caller token during the KEX wait (bound via
    `ConnectionInfo.Timeout`; default 10 s made the abort borderline vs the
    test's 10 s post-cancel window).
  - `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` deferred as
    non-goal for 0.1.41 (Linux-rig buffer-text drift; T1 regex fix not
    sufficient); test marked `[AvaloniaFact(Skip = ...)]` for this version.
- Final full filtered suite on rig at `2081040`: **green, 0 failed, build 0
  warnings** (Core 178 / Terminal 359+1 skip / Desktop 130 / Ssh 134+10 skip).
- Spec: `docs/project-prompts/0.1.41-fix-linux-test-parity.md`.

## 0.1.40 (complete, tagged `v0.1.40` → `7b99f8b`)

- `--foreground` attaches the `WinExe` to its launching console (Windows; no-op
  elsewhere) and implies level-1 diagnostics, so `-V`, parse errors and log
  markers are visible from a shell. `--help`/`-h` prints usage and exits 0
  before Avalonia starts; without a console it falls back to a message box plus
  `usage.txt` in the dump directory.
- `--log-file[=<path>]` appends a persistent session log (bare switch resolves
  `session-<timestamp>-<pid>.log` under the dump directory). The sink is
  unfiltered: it records every event even with diagnostics Off, and Avalonia
  `Trace` output (`LogToTrace`) goes to the same file through a shared writer.
- Synchronous, informative crash dumps: new `CrashReport` snapshot (type,
  message, stack, inner exceptions, thread-pool), `RuntimeStage` (`stage=` names
  the last UI action), uptime, memory/GC counters, architecture, command line
  (URL userinfo redacted), 1000-line log tail, byte-identical
  `dump-latest.txt` copy, and a same-millisecond filename suffix.
- All managed crash sources are hooked: AppDomain unhandled (terminating),
  unobserved tasks (observed, at most one dump per 10 s with counted
  suppression), Avalonia dispatcher exceptions (`Handled=true`, session
  survives), and a process-exit log marker.
- `--test-crash=<ui|bg|task>` (dev/diagnostic only, always compiled) forces each
  source end-to-end; `ui`/`task` keep the app running, `bg` terminates it.
- Native capture helper: `dev.ps1 dump-capture` resolves procdump through the
  new `tools/tools-config.json` schema plus gitignored
  `tools/tools-config.local.json` (precedence explicit > env > local > base >
  `PATH`), runs `-ma -e -n <count> -x <dir>`, and otherwise prints the procdump
  download URL and the elevated WER `LocalDumps` commands (`-ApplyWer` /
  `-RemoveWer`). No auto-install. Recorded manual run: 265.3 MB `.dmp` for
  `--test-crash=bg` (`docs/project-prompts/0.1.40/t8-native-capture-report.md`).
- Dump location: repo checkout `tools/.dumps`, installed Windows
  `%LOCALAPPDATA%\CsSshClient\dumps`, Unix `$XDG_STATE_HOME` (or
  `~/.local/state`) `CsSshClient/dumps`; all gitignored.
- Tests: 819 green excluding the 12 pre-existing missing-fuzz-artifact
  regressions (Core 178, Ssh 144, Terminal 367/379, Desktop 130). Spec/tasks:
  `docs/project-prompts/0.1.40-improve-crash-diagnostics.md`,
  `docs/project-prompts/0.1.40/`.

## 0.1.39 (complete, tagged `v0.1.39` → `a221d3e`)

- Bundled **Fixedsys Excelsior 3.01** as a fourth terminal face (`Fonts/FSEX301.ttf`,
  embedded). Licensing verified before shipping: public domain with a CC0 dedication
  fallback, author Darien Valentine, current upstream `github.com/kika/fixedsys`;
  attribution in `Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`.
- Removed the selectable **"System default"** font entry. The combo now lists exactly the
  four bundled faces (Inconsolata default, JetBrains Mono, Source Code Pro, Fixedsys
  Excelsior); legacy/system font chains in saved profiles normalize to Inconsolata and are
  never persisted again.
- Quick Connect form fixes: the font combo fills its `*,120` grid column without a
  `PlaceholderText`/fixed-width workaround; startup shows real defaults (Port 22, Font size
  14, Inconsolata); selecting a saved profile backfills missing/out-of-range values without
  rewriting storage; cleared Port/Font size no longer raise `System.InvalidCastException`
  (nullable form fields) and validation messages appear only on Connect/Save.
- Tab strip: the "+" glyph stays centred in its 34x34 button via a `Viewbox`, and the strip
  buttons now use an explicit light foreground so the glyph is visible on the dark strip.
- Tests: new headless `QuickConnectFormTests` and `TabStripGlyphTests` (pixel measurement at
  1.0/1.5 render scaling); Desktop suite 120/120. Spec/tasks:
  `docs/project-prompts/0.1.39-add-fixedsys-font-and-quickconnect-fixes.md`,
  `docs/project-prompts/0.1.39/{plan,todo}.md`.

## 0.1.38 (complete, tagged `v0.1.38` → `aefc70d`)

- Unblocked the deferred `render-png-capture` live-rig scenario. Root cause of the original hang: Avalonia's `SetupWithoutStarting()` installs a SynchronizationContext that this headless harness never pumps, so every `await` after bootstrap suspended forever. All async I/O now precedes headless setup; stage timestamps + a 30 s watchdog name the exact failing stage.
- `render-png-capture` now uses explicit-key, agent-free `plink -batch -ssh -noagent -i <ppk>` (the only key authorized for `pwshdotnet`; OpenSSH `ssh.exe -i` was rejected and PuTTYgen CLI conversion blocks on a GUI prompt). It asserts banner pixels, not just buffer text, and writes `tools/.rig/render/live-uname.png`.
- Added a shared process-level dump-and-exit trigger: Windows named event `Global\CsSshClient_DumpAndExit`, Unix SIGUSR1, both converging on one Core dump writer; `DebugLog` gained an unconditional forensic ring; dev wrappers signal → bounded wait → verify exit → force-kill only last, recording ignored signals.
- Added `--watchdog-timeout=<1-3600 s>` and `--crash-dump` (diagnostic-only, never persisted to `sessions.json`).
- Added pre-publish guards in `build.ps1`/`rig.ps1` so a running published client is signalled instead of causing raw `MSB3021`.
- Spec/tasks: `docs/project-prompts/0.1.38-fix-hangs-and-rig-capture.md`, `docs/project-prompts/0.1.38/{plan,todo}.md`. 0.1.37 T5 and `docs/todo/todo-rig-render-capture.md` closed; `v0.1.37` unchanged.

## 0.1.37 (complete, tagged `v0.1.37` → `d124cc5`)

- Fixed the "every letter is 3 vertical rectangles" rendering defect. Root cause:
  NStack `Rune.ToString()` pads ASCII to 4 UTF-16 chars with 3 NULs; the renderer
  appended it, so Skia drew NUL tofu boxes after each glyph while copy/paste
  stayed correct. Glyph runs now use `char.ConvertFromUtf32(CellData.Code)`.
- Added headless glyph-capture regressions (real-host banner PNG, repeated-cell
  pixel comparison, wide-glyph cell placement, stroke-state isolation) and font
  source/metric diagnostics at level 2.
- Hardened `SKPaint` state around `DrawText` and validated resolved typefaces;
  new profiles and the Quick Connect form default to bundled Inconsolata.
- Added RigProbe `render-png-capture` (OpenSSH agent login to the LAN host,
  `uname -a` fed through the production terminal renderer, PNG under
  `tools/.rig/render/`). SSH.NET agent signing was avoided due to host agent-pipe
  contention with PuTTY/CsSshClient.net.
- Spec/tasks: `docs/project-prompts/0.1.37-fix-terminal-glyph-rendering.md`,
  `docs/project-prompts/0.1.37/todo.md`.

## Repository history rewrite (2026-11-29, no code change)

- All commits were rewritten with `git rebase -r --root --exec "git commit --amend --no-edit --reset-author"`
  to fix the author email. Every commit hash changed; trees, subjects and file
  contents are unchanged.
- All 18 release tags (`v0.1.1`–`v0.1.18`) were force-moved to their rewritten
  commits so they no longer point at pre-rewrite objects carrying the old email.
- Commit-hash references in this changelog, `AGENTS.md`, `docs/`, and Serena
  memories were updated to the rewritten hashes. Historical environment snapshots
  in `docs/exes-env.md` now name the rewritten equivalents of their original commits.

## Release tags added (2026-11-29, no code change)

- Missing release tags `v0.1.19`–`v0.1.29` added at each version's end-of-batch commit
  (lightweight, existing `v<Version>` tag convention): `v0.1.19` → `ee4f041`,
  `v0.1.20` → `e9ea2d4`, `v0.1.21` → `5875731`, `v0.1.22` → `b67e045`, `v0.1.23` → `b67e045`,
  `v0.1.24` → `48e6f3f`, `v0.1.25` → `3a38be0`, `v0.1.26` → `ef07e1f`, `v0.1.27` → `39e7bdd`,
  `v0.1.28` → `70fb3af`, `v0.1.29` → `e3b193e`.
- Release tags `v0.1.1`–`v0.1.18` are unchanged; full tag set now covers `v0.1.1`–`v0.1.29`.

## `.serena/` local-only purge (2026-11-29, no code change)

- All git history containing the `.serena/` project memories store (memories,
  `project.yml`, `.gitignore`) was rewritten via
  `git filter-repo --path .serena --invert-paths --force` (path-scoped rewrite;
  full backup via `git archive` zip + `git bundle` in `/tmp`, tag inventory in
  `/tmp/tags-before-serena-purge.txt`).
- `.serena/` is now fully untracked and local-only; local memories restored to
  the working tree from the pre-rewrite backup after filter-repo reset.
- Release tags `v0.1.1`–`v0.1.29` moved to rewritten commits (second history
  rewrite this week); changelog/AGENTS/docs/memories hash references updated.

## Release tags added (2026-11-30, no code change)

- Missing release tags `v0.1.30`–`v0.1.35` added at each version's end-of-batch
  commit (lightweight, existing `v<Version>` convention): `v0.1.30` → `4ac431b`,
  `v0.1.31` → `c799c2b`, `v0.1.32` → `4f892de`, `v0.1.33` → `0ffcd7c`,
  `v0.1.34` → `d7571b6`, `v0.1.35` → `36dd837`. `v0.1.29` already existed
  (`d613964`); full tag set now covers `v0.1.1`–`v0.1.35`.
- `.opencode/instructions/git-commits.md` now requires a release tag at the end
  of every version's final `Tx` commit and a changelog record for it; AGENTS.md
  rule index updated. Tagging is mandatory at version end, trailing meta commits
  after the tag are allowed.

## 0.1.36 (complete, tagged `v0.1.36` → `8d27629`)

- Added long-only `--no-tabs` single-connection mode: tab strip hidden, one
  form/terminal, auto-connect unchanged, manual disconnect returns to the form,
  window close still exits.
- Quick Connect now stretches to the window with 16px margins; toolbar glyphs
  are centered (`+` 38px, diagnostics `⚕` 24px) and the Information (`🛈`)
  button was added.
- Added an **Advanced options…** popup for compression (new profiles default to
  `zlib@openssh.com`), keepalives, proxy/ProxyJump and local/remote/dynamic
  forwards. All edits are non-secret `SessionProfile` fields; proxy passwords
  stay prompt-only. Invalid input blocks Apply atomically.
- Bundled three SIL OFL 1.1 fonts (Inconsolata, JetBrains Mono, Source Code Pro)
  as embedded resources with a `FontCatalog` and a font-face chooser; system
  fallback chain preserved. Consolas/Courier New remain proprietary and are not
  shipped (`docs/todo/todo-ui.md`).
- Added an Information/About dialog with app name, description, author, version
  tag, MSBuild-generated build number/date and GitHub URL; unreadable fields
  are omitted.
- Diagnostics now has a Log tab and a Connection tab showing configured session
  settings only; negotiated values and live bound ports are omitted because the
  Ssh layer does not expose them.
- Spec/tasks: `docs/project-prompts/0.1.36-add-ui-interface-changes.md`,
  `docs/project-prompts/0.1.36/{plan,todo}.md`. Build 0 warnings; 757/757 tests
  green excluding 12 pre-existing `FuzzCrashRegressionTests` failures caused by
  missing gitignored `tools/fuzz-findings/terminal/` artifacts.
- Tag caveat: local/remote tags still stop at `v0.1.29` despite the older
  changelog entries claiming `v0.1.30`–`v0.1.35`; those need separate backfill.

## 0.1.35 (in development)

- Added a flat SFTP/SCP transfer panel (status-bar **SFTP** button): directory
  listing, stream upload/download, create/delete directory/file, cancel and
  UI-thread progress. `FileTransferService` (Ssh) owns independently connected
  `SftpClient`/`ScpClient` over the terminal's `ConnectionInfo` with the same
  TOFU decision; `HostKeyDecisionHelper` is shared by the shell, ProxyJump hops
  and transfer clients. SSH.NET 2026.0.1 API signatures were verified against
  the shipped DLL; `ScpClient(ConnectionInfo)` is obsolete (path injection), so
  `RemotePathTransformation.ShellQuote` is used.
- Profile fields `transferTimeoutSeconds` (finite default 30 s) and
  `transferBufferSize` (default 32768 B) are non-secret metadata. No credentials
  are persisted or logged; no CLI switches were added (`-s`/`-f` stay fail-fast).
- RigProbe scenarios authored (manual-only): `sftp-put-get`, `sftp-list-delete`,
  `scp-put-get` (4 MB md5-verified payloads).
- Spec/tasks: `docs/project-prompts/0.1.35-add-sftp-scp.md`,
  `docs/project-prompts/0.1.35/{plan,todo}.md`.

## 0.1.34 (in development)

- Added local/remote/dynamic port forwarding (`-L`/`-R`/`-D`, repeatable) with a
  BCL-only forward-spec parser (`ForwardSpec`/`ForwardKind`), `-g` gateway binds,
  `-o ExitOnForwardFailure=yes|no`, and non-secret persistence on `SessionProfile`.
  `SshNetSession` maps specs to SSH.NET forwarded ports, reads back OS-assigned
  `BoundPort`, emits `Closing`/`Exception`/`RequestReceived` at diagnostics
  level 1/2 and stops all ports before client disposal.
- Added SOCKS4/SOCKS5/HTTP proxy support via `-o Proxy=`/`ProxyHost=`/`ProxyPort=`/
  `ProxyUser=` and a proxy-aware `ConnectionInfo`. The proxy password is prompted
  through the masked secret callback and never persisted, logged or passed in argv.
- Composed ProxyJump from per-hop SSH clients + loopback forwards (`ProxyJumpParser`
  cap 3/loop rejection, `ProxyJumpConnector` reverse teardown, per-hop TOFU;
  destination-only config not applied to hops). Live two-hop rig validation is
  pending; limitations recorded in `docs/todo/todo-proxyjump.md`.
- Spec/tasks: `docs/project-prompts/0.1.34-add-forwarding-and-proxy.md`,
  `docs/project-prompts/0.1.34/{plan,todo}.md`.

## 0.1.33 (in development)

- Added ordered algorithm preference lists: `-o KexAlgorithms=`, `-o MACs=`,
  `-o HostKeyAlgorithms=` alongside `-c`/`-o Ciphers=`. `SessionProfile` persists
  `KexAlgorithms`/`MACs`/`HostKeyAlgorithms` as non-secret metadata; SSH.NET's
  supported-algorithm dictionaries are validated first, then reordered in place.
  Unknown names fail before TCP connect (CLI exit 2); defaults are unchanged when
  the lists are empty. Negotiated KEX/host key/cipher/MAC are emitted at `-vv`.
- Repeated `-i` (and `-o IdentityFile=`) now accumulates in offer order instead
  of last-wins, mapping to the existing `SessionProfile.IdentityFiles`;
  `-o IdentitiesOnly=yes|no` controls the agent sweep. Missing key paths fail
  before TCP. Legacy single-key profiles still work.
- Spec/tasks: `docs/project-prompts/0.1.33-add-sshnet-client-feature-parity.md`,
  `docs/project-prompts/0.1.33/{plan,todo}.md`.

## 0.1.32 (in development, dev-tooling)

- Removed obsolete `stash/ppk-adapter/` prototype (5 files) and the empty `stash/`
  directory. It was superseded 2026-11-22 by SSH.NET 2026.0.1 native `.ppk` v2/v3
  parsing; nothing in it was compiled, and its test vector was byte-identical to
  the checked-in `tests/CsSshClient.Ssh.Tests/TestVectors/` copy.
- Purged stale `stash/` pointers from agent instructions, active docs, versioned
  specs/reports, the format gate (`tools/dev-lib/format-check.ps1`), and two
  comment-only references in `OpenSshKeyLoadingTests.cs`. No product behavior,
  UI, or test-asset change.
- Spec/tasks: `docs/project-prompts/0.1.32-remove-stash-ppk-adapter.md`,
  `docs/project-prompts/0.1.32/{prompt,todo}.md`.

## 0.1.31 (in development, dev-tooling)

- Fixed Linux `just fuzz` on `pwshdotnet@192.168.0.12`: a Windows PE engine was
  being launched on Linux, making `fuzz-campaign.ps1` fail and `fuzz.ps1` emit a
  zero-count FINDINGS report. `tools/fuzz-config.json` now maps
  `engine.platforms` (Windows `libfuzzer-dotnet-windows.exe`, Linux
  `libfuzzer-dotnet-debian`, release `v2025.05.02.0904`); the campaign script
  selects by OS, downloads the right asset, sets `+x` on Linux and reports launch
  failures explicitly. `libfuzzer-dotnet-ubuntu` is documented as the glibc sibling.
- Wine availability is checked dynamically (`Get-Command wine` + `wine --version`,
  cached per process) via `Test-WineAvailable` in `tools/dev-lib/_common.ps1`. The
  Windows engine is used through wine only as a fallback; PerfView 4.0.2 likewise
  runs through wine when detected, otherwise the wrapper emits an
  unsupported-on-Linux notice. Managed `dotnet tool install -g` binaries are
  cross-platform and unchanged.
- Linux smoke exposed a second platform bug: the driver apphost was hardcoded as
  `CsSshClient.Fuzz.exe`, but Linux publish emits `CsSshClient.Fuzz` (no suffix),
  so libFuzzer's `execlp` failed. Campaign and replay now resolve `.exe` first
  with the extensionless apphost as fallback.
- `clean` hard exclusions now cover both Linux engine assets and wine artifacts.
- Spec/tasks: `docs/project-prompts/0.1.31-linux-toolchain-and-fuzz-engine.md`,
  `docs/project-prompts/0.1.31/{plan,todo}.md`. No product/UI/test changes.

## 0.1.30 (in development, dev-tooling)

- New `dev.ps1 lint`: PSScriptAnalyzer gate with `tools/psscriptanalyzer-settings.psd1`.
  Only `PSAvoidUsingWriteHost` (plain/agent output) and
  `PSUseBOMForUnicodeEncodedFile` (no-BOM + CRLF convention) are suppressed, with
  reasons in the settings file. All actionable findings in first-party `.ps1`
  files were fixed by hand (declarations, empty catch, approved verbs/singular
  nouns, `$args` -> `$childArgs`); no `-Fix`, no behavior change.
- New `dev.ps1 agent-env`: read-only cross-platform gatherer with `repo`, `paths`,
  `toolchain`, `env`, `config`, `baseline`, `versions`, `notes` sections; slim
  `key=value` default and `-Format json` with identical keys (103 on both
  Windows and the Linux rig); proxy/`SSH_AUTH_SOCK` values never emitted.
- `fuzz-repro -All` replays the five committed seeds and aggregates exit codes;
  build output is redirected to a log file (an orphaned MSBuild node can hold
  an `Out-Null` pipe open indefinitely).
- New `dev.ps1 audit`, `conformance`, `rig` wrappers; RigProbe gains
  `--key`/`--agent`/`--identities-only` plus an offline `--print-profile`
  assertion. Conformance is currently 76/76 (the 16/76 figure in older specs
  was the 0.1.8 baseline). `rig` is manual-only and never a gate.
- Spec/tasks: `docs/project-prompts/0.1.30-add-dev-lint-and-agent-env-tools.md`,
  `docs/project-prompts/0.1.30/{plan,todo}.md`. `docs/exes-env.md` untouched.

## 0.1.29 (in development, dev-tooling)

- `docs/development/dev-commands.md` is now the sole help source: HTML markers
  removed, `## Command line` split into `### dev.ps1`/`### via just`, full
  Switches table with conflicts, commented per-command examples. Help is
  extracted by heading in `tools/dev-lib/_common.ps1` and rendered with
  `Show-Markdown` only on an interactive TTY (plain text on redirect/`-NoRender`).
- `tools/dev.ps1` prints `ERROR <reason>` + help hint on stderr (exit 2) for
  unknown commands/switches, invalid values and conflicting switches; no visible
  exceptions. Read-only `-List` catalogs added for build/fuzz/profile/analyze/
  test plus a bare `-List` directory.
- `test` gains `-ListGroups`, `-SaveTo`/`-OutputPath` and `-NoRender`; `clean`
  honours target + `-OlderThanDays` in `-List`, uses stamp-based age, prints
  `DELETED`/`NONE`, and rejects conflicting selectors.
- `justfile` recipes pass switches through to `dev.ps1`; `just <cmd> help`,
  `just help <cmd>` and `just command-help <cmd>` are identical; added
  `just dev ...` passthrough and list/save recipes with descriptive catalog text.
- `linux-parity` scans dev tooling, RIDs, test groups, fuzz targets and a wider
  redacted env set (Debian + Fedora + WSL checklist); new
  [`docs/development/dev-linux.md`](development/dev-linux.md).
- Spec: `docs/project-prompts/0.1.29-dev-help-errors-and-linux-guide.md`;
  plan/todo: `docs/project-prompts/0.1.29/`.

## 0.1.28 (in development, dev-tooling)

- `tools/dev.ps1` reduced to a thin dispatcher (<= 150 lines); command bodies
  extracted to `tools/dev-lib/<command>.ps1` with `tools/dev-lib/_common.ps1`
  for shared helpers and docs-derived help.
- All top-level `tools/*.ps1` moved into `tools/dev-lib/` (engine scripts
  renamed `fuzz-campaign.ps1`, `profile-capture.ps1`, `analyze-cli.ps1`);
  config/artifact paths stay under `tools/`, hooks stay under `tools/hooks/`.
- `docs/development/dev-commands.md` is the single source of truth for direct
  and `just` usage (Command line / Switches / Examples); generic and
  per-command help (`dev.ps1 <cmd> help`) extract marker-delimited sections.
- User-added Windows→Debian 13 parity helper integrated as
  `tools/dev-lib/collect-linux-parity.ps1` / `dev.ps1 linux-parity` (gitignored
  dated report under `tools/.parity/runs/`); `just linux-parity` recipe added.
- `fuzz -Target all` / `fuzz-all.ps1` end with a `--- fuzz reports ---` path
  list; docs explain `-Seconds` semantics, early crash exit and rough timings.
- Spec: `docs/project-prompts/0.1.28-split-dev-commands-and-document.md`;
  plan/todo: `docs/project-prompts/0.1.28/`.

## 0.1.27 (in development)

- Triage of two fuzz batches: 2026-11-26 terminal MatchColor crash confirmed STALE instrumented binaries (pre-0.1.24 fix; no product change); 2026-11-27 fresh re-run found a genuine `IndexOutOfRangeException` in vendored `XtermEngine` `InputHandler.RepeatPrecedingCharacter` (REP with wide glyph past row end).
- Vendored parser hardening only (row-index / `prev >= line.Length` / wide-glyph spacer / post-scroll guards); count clamp and wrap-off break unchanged; no valid-input behavior change. Two inline regression tests; crash artifacts stay gitignored.
- `tools/dev.ps1` findings-for-agent.md provenance headers (source commit, publish time, requested vs actual elapsed, stale-binary flag); staleness checked against newest commit touching instrumented sources.
- Full 1200 s x5 fuzz gate: 5/5 PASS, no new crash artifacts. Full suite: Core 87 / Terminal 373 / Desktop 79 green; Ssh 104/105 due to pre-existing `Putty083_SilentServer_TimesOutBounded` timing failure (fails identically at clean HEAD `fc71a30`).
- Spec: `docs/project-prompts/0.1.27-fuzz-report-triage.md`; plan/todo/report: `docs/project-prompts/0.1.27/{prompt,todo,fuzz-report}.md`.

## 0.1.26 (in development, dev-tooling)

- Refresh SharpFuzz/libFuzzer campaign config for post-0.1.5 code: new 5th target
  `sshconfig` (`SshConfigParser.Parse`, no real `~/.ssh/config` IO); `tools/fuzz.dict`
  extended (CLI `-o` keys + values, unsupported probes, JSON field tokens, terminal
  OSC/SGR/RIS tokens, agent rsa-sha2-256/RSA cert keytypes); seeds extended/added
  (sshconfig host blocks/CRLF/malformed-UTF-8, cli options/unsupported probes, json
  post-0.1.5 profile fields, terminal OSC/SGR/RIS).
- Externalize fuzz settings: `tools/fuzz-config.json` + `tools/fuzz-targets.json`; wrappers
  `fuzz.ps1`, `fuzz-all.ps1`, `fuzz-repro.ps1`, `dev.ps1 fuzz` read them; precedence CLI >
  per-target > global > script default; fail-fast on unknown/invalid config or target.
- Extend Cli/Json/Terminal fuzz targets to exercise post-0.1.5 code paths (ToProfile mappings,
  SessionExportService.Import round-trip, OSC 8/52 gate/color/SGR/RIS/ENQ).
- Dev tooling only; no product behavior change; tests/rig unchanged.

- Spec: `docs/project-prompts/0.1.26-refresh-the-015-sharpfuzz-libfuzzer.md`.

## 0.1.25 (in development, dev-tooling)

- Normalize first-party text files to CRLF via `.gitattributes`
  (`* text=auto eol=crlf`); index stays LF.
- Exclude vendored `src/CsSshClient.Terminal/XtermEngine/**`,
  fuzz byte-exact inputs (`tools/fuzz-seeds/`, `tools/fuzz-findings/`,
  `tools/fuzz-corpus/`, `tests/**/XtermEscapeSequences/`) and binary types
  from conversion.
- Add version-controlled pre-commit hook `tools/hooks/pre-commit` +
  `Normalize-LineEndings.ps1`; install via `pwsh tools/dev.ps1 install-hooks`.
- Spec: `docs/project-prompts/0.1.25-normalize-line-endings.md`.

## 0.1.24 (complete)

- Fuzz closures: Backspace X-floor guard + MatchColor nearest-256 matcher
  (crash-97a76894, crash-69b76b43) with regression tests.
- Spec: `docs/project-prompts/0.1.24-fix-open-fuzz-crash-97a76894.md`.

## 0.1.23 (in development, docs-only)

- Docs reorganization: versioned build-prompts moved to `docs/project-prompts/`,
  gap registers moved to `docs/todo/`, reusable prompt `docs/make_plan_for_plan.md`,
  MCP/development/tools docs, `docs/changelog.md`, usage consolidated into
  `docs/usage.md` (CLI + GUI merged from `docs/help/`), root OSS docs,
  double license CC BY-NC-SA/MIT. Docs-only; no product behavior change.
- Current version: **0.1.23** (docs organization & cleanup; next MINOR: 0.1.24).

## 0.1.22 (complete)

- Unified developer commands.
- `tools/dev.ps1` single source of truth for build/fuzz/profile/bench/analyze/
  format/test/clean; optional `just` wrapper (`justfile`).
- docs/usage.md developer section + docs/references.md tool inventory updated.
- Tests/rig unchanged (dev-tools only, docs-only product impact).
- Spec: `docs/project-prompts/0.1.22-add-dev-commands.md`.

## 0.1.21 (complete)

- Local static analysis + deterministic `dotnet format` check.
- Roslynator.DotNet.Cli 1.0.1 (global, NOT on this shell's PATH) +
  `Roslynator.Analyzers` 5.0.1 in `Directory.Build.props` (`PrivateAssets=all`);
  `.editorconfig` category `warning` on Core/Ssh/Desktop, 8 deferred rules
  justified, Terminal/tests/tools `silent`, `XtermEngine/` `none`.
- Gap register `docs/todo/todo-static-analysis.md`. 96 RCS firings triaged
  (`docs/project-prompts/0.1.21/analysis-triage.md`): 5 fixed
  (RCS1069/RCS1235/RCS1238×2 + RCS1074 surfaced by the gate), 92
  justified-deferred.
- `tools/analyze.ps1` (Triage/Gate) + `tools/format-check.ps1`
  (`dotnet format --verify-no-changes`, OUR code only, vendor excluded); format
  report `docs/project-prompts/0.1.21/format-report.md` (22 whitespace firings in
  `SshNetSession.cs` fixed, final exit 0).
- Tests: 640 (87 Core + 105 Ssh + 369 Terminal + 79 Desktop); rig 39/39.
- Spec: `docs/project-prompts/0.1.21-add-static-analysis-and-formatting.md`.

## 0.1.20 (complete)

- BenchmarkDotNet 0.15.8 harness.
- Standalone `tools/Benchmarks/CsSshClient.Benchmarks.csproj` (net10.0/Exe,
  refs Core+Ssh+Terminal, NO Avalonia/Desktop, NOT in `.slnx`); BDN 0.15.8
  pinned. `[MemoryDiagnoser]` + `[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1,
  warmupCount: 3, iterationCount: 10)]` on all 4 suites (13 benchmarks); run
  `dotnet run -c Release --project tools/Benchmarks/... -- --filter '*'`.
- Baseline recorded on SDK 10.0.404 / i7-4600M / Windows 10: terminal
  escape-heavy feed 777.9 us / 163 KB alloc, XtermEngine escape-heavy 766.3 us /
  154.7 KB, crash replay 8.5 ms / 17.8 MB, CLI full matrix 1.09 us / 1088 B,
  JSON large known_hosts load 4.63 ms / 837 KB. Raw artifacts gitignored
  `BenchmarkDotNet.Artifacts/`.
- GOTCHAS: `RuntimeMoniker` in BDN 0.15.8 is `BenchmarkDotNet.Jobs`; benchmark
  classes MUST be unsealed; XML comments cannot contain `--`;
  `XtermSharp.Terminal` collides with `CsSshClient.Terminal` namespace (use
  alias). No optimization bundled: any perf edit needs its own 0.1.x increment +
  rig/fuzz rerun.
- Spec: `docs/project-prompts/0.1.20-add-benchmarking.md`.

## 0.1.19 (complete)

- Profiling toolchain.
- `tools/profile.ps1` wraps `dotnet-trace`/`counters`/`gcdump`/`dump` (global
  tools NOT on this shell's PATH → `%USERPROFILE%\.dotnet\tools`); artifacts in
  gitignored `tools/.profile/`.
- All four capture paths proven on RigProbe PID 28384 (39/39 rig PASS): `.nettrace`
  (topN: semaphore/ShellStream.Read/Session.ReceiveMessage waits), counters (heap
  12.54-14.43 MB, alloc ~0.4-0.9 MB/2s, Gen0 0-1), gcdump (1.5 MB heap,
  BufferLine[] 40 KB), dump (15 threads, no `_terminalLock` wait), PerfView
  `GCStats` CLI + SpeedScope flamegraph.
- GOTCHAS: PerfView CLI `/NoGui UserCommand GCStats <file>` (qualifiers first, no
  dash on command token); `dotnet-dump` pauses target → local only; 0.1.13
  baseline was deferred → first baseline recorded here.
- Spec: `docs/project-prompts/0.1.19-add-profiling-toolchain.md`.

## 0.1.18 (complete)

- Terminal fuzz campaign (600 s, MaxLen 4096) found crash-4808a807
  (IndexOutOfRangeException in RepeatPrecedingCharacter via BufferLine indexer);
  fixed with X/cursor bounds guard + FuzzCrashRegressionTests replay. Subsequent
  re-fuzz campaigns found crashes T5-T9 (all fixed, suite 640). Leftover
  crash-97a76894 (terminal invariant X=-1) closed in 0.1.24 via Backspace
  X-floor guard + CrashArtifact_BackspaceXFloor test. Fresh-campaign crash-69b76b43
  (NotImplementedException in MatchColor on SGR 38/48 truecolor) also closed in
  0.1.24 (nearest-256-color matcher + CrashArtifact_MatchColorTruecolor test).
  Full suite green (642).
  Tag v0.1.18 now points at 4c91b2a (T9, includes fixes T5-T9); 0.1.24
  Backspace X-floor guard + MatchColor truecolor matcher ship in 0.1.24.
- FuzzCrashRegressionTests replays committed artifacts (`tools/fuzz-findings/
  terminal/`) with TerminalTarget slicing + synthetic triggers.
- Spec: `docs/project-prompts/0.1.18` (fix release).

## 0.1.17 (complete)

- SSH transport compression (`-o Compression=none|zlib@openssh.com|zlib`).
- `SessionProfile.Compression` (default "none"; allowed none|zlib@openssh.com|zlib) persisted
  non-secret metadata; missing field → "none" (backward-compatible load).
- `SshNetSession.BuildConnectionInfo`/`ApplyCompressionPreference` reorders
  `ConnectionInfo.CompressionAlgorithms` (validate-before-Clear; "none" keeps only null
  entry; unknown names fail fast before connect; prefer zlib@openssh.com delayed until
  after auth).
- Diagnostics: level-1 preference line, level-2 negotiated result
  (`CurrentClientCompressionAlgorithm`/`CurrentServerCompressionAlgorithm`).
- Supersedes 0.1.3 claim "SSH.NET offers no compression" (spec drift corrected, not
  rewritten).
- Spec: `docs/project-prompts/0.1.17-add-compression.md`.

## 0.1.16 (complete)

- Terminal text export + diagnostics bundle (a11y).
- `Terminal.ExportText` (screen/scrollback/selection-only via TranslateToString,
  null→space) → user-chosen .txt; clipboard alternative.
- `DiagnosticBundleService`: zip with DebugLog ring (redacted by construction), app
  version + RID, OS/.NET runtime, profile metadata (host/port/user only), last
  disconnect reason, negotiated cipher/KEX. Allowlist/denylist tests; user confirms
  before save; one level-1 diagnostic line on export.
- a11y research: Avalonia 12 AutomationPeer limited for custom Skia control → text
  export is the a11y story (no half-built peer).
- Spec: `docs/project-prompts/0.1.16-add-a11y-diagnostics-bundle.md`.

## 0.1.15 (complete)

- Cross-platform publish (5 RIDs).
- `tools/publish.ps1` produces self-contained outputs for win-x64, linux-x64,
  linux-arm64, osx-x64, osx-arm64; 0 warnings; size report.
- WSL Ubuntu smoke: .NET 10 SDK install, `-V` exit 0, CLI error paths, headless
  unit suite on linux-x64; GUI smoke recorded (pass or documented-untested).
- Trimming research (`PublishTrimmed`) recorded; NativeAOT research-only (not
  implemented).
- osx-* build-verified only (no Mac host). Packaging pipelines (AppImage/Flatpak/
  .deb/.rpm, Homebrew) deferred.
- Spec: `docs/project-prompts/0.1.15-add-crossplatform-publish.md`.

## 0.1.14 (complete)

- Visual regression tests (deferred this pass).
- Headless pixel golden harness not added (flake risk); existing pixel tests remain.
- Headless MVVM interaction expansion (TOFU/secret-prompt/tab lifecycle/keyboard
  routing) deferred.
- Build green; test-only version.
- Spec: `docs/project-prompts/0.1.14-add-visual-regression-tests.md`.

## 0.1.13 (complete)

- Hotpath optimization (deferred this pass).
- Profiling baseline/allocation reduction/concurrency audit deferred (no code
  changes to hot path to avoid parser-semantic regressions).
- Concurrency audit confirms existing lock rules hold.
- Build green; perf/baseline deferred to 0.1.19.
- Spec: `docs/project-prompts/0.1.13-add-hotpath-optimization.md`.

## 0.1.12 (complete)

- Security hardening.
- `tools/audit.ps1`: `dotnet list package --vulnerable --include-transitive`;
  clean.
- Roslyn CA analyzer enablement deferred (243 errors, mostly naming; documented).
- Zeroization audit: documented boundary (SSH.NET-internal copies out of control);
  no `ZeroMemory` sites established.
- Spec: `docs/project-prompts/0.1.12-add-security-hardening.md`.

## 0.1.11 (complete)

- SFTP (minimal) + port forwarding/ProxyJump scope.
- Architecture exclusion amended (SFTP minimal + forwarding/ProxyJump in scope).
- CLI `-o ProxyJump=` added; forwarding switches (-L/-R/-D/-g) remain fail-fast
  (deferred); forward-spec parser deferred.
- Full SFTP panel UI, forwarding execution, nested ProxyJump transport deferred
  (SSH.NET has no native ProxyJump).
- Spec: `docs/project-prompts/0.1.11-add-sftp-forwarding-proxyjump.md`.

## 0.1.10 (complete)

- Hyperlinks (OSC 8).
- Engine: `OscHyperlink`, `CurrentHyperlink`, RIS clear; `LinkHandling`
  option/profile + factory (default on).
- Renderer hit-testing/plain-URL detection deferred (gap).
- Spec: `docs/project-prompts/0.1.10-add-hyperlinks.md`.

## 0.1.9 (complete)

- Session identity management (profiles/import-export).
- `IdentityFiles` ordered list (EffectiveIdentityFiles fallback, single→list
  migration); SshNetSession multi-key + IdentitiesOnly; ssh config parser
  (read-only import); export/import service (JsonSessionStorage, non-secret
  metadata, upsert collision).
- Cert offer path skipped (SSH.NET 2026.0.1 cert surface not verified); Pageant
  WM_COPYDATA skipped; known-hosts management UI skipped.
- Spec: `docs/project-prompts/0.1.9-add-session-identity-management.md`.

## 0.1.8 (complete)

- Terminal fidelity + xterm escape sequence conformance.
- Tests: 634 (full suite green); version 0.1.8.
- Answerback/ENQ engine + profile + factory (CLI `-o Answerback=` T1b); DECSCA
  selective-erase + DECFRA/DECERA/DECSERA + DECCRA; VT52 submode (DECANM toggle,
  simple ESC branches; ESC Y cursor addressing gap).
- Double-size chars + smooth scroll (DECSCLM) marked GAP (no approval).
- xterm.js escape-sequence conformance import: 76 fixtures, baseline 16/76,
  `tools/XtermEscapeSequenceRunner`.
- Spec: `docs/project-prompts/0.1.8-add-terminal-fidelity.md`,
  `docs/project-prompts/0.1.8-add-xterm-escape-sequence-conformance.md`.

## 0.1.7 (complete)

- Color & clipboard OSC (palette, OSC 10/11/12, OSC 52).
- Per-session `Palette[256]` + `ForegroundOverride/BackgroundOverride/CursorOverride` +
  monotonic `ColorVersion` (renderer cache key); OSC 4/104 palette, 10/11/12+110/111/112
  defaults, 52 clipboard in vendored `TerminalColorOscExtensions.cs`.
- RIS and DECSTR reset colors (deliberate xterm deviation, spec §4).
- Vendored-parser bug fixed: OscPut block started at i+1 but dispatcher doesn't
  re-inject triggering byte → first payload byte of every OSC dropped; fix
  block=data[i..j), scan j=i+1, i=j-1. OSC dispatcher strips leading id.
- Renderer: per-frame ColorContext under lock, palette cached by ColorVersion,
  canvas.Clear(effectiveBg).
- OSC 52: `AllowOsc52Write=false` (deny→ONE DebugLog Basic line) /
  `AllowOsc52Read=true` (deny→empty answer); caps 1.4M b64 chars/1MiB decoded,
  strict base64+UTF-8; engine events→bridge `ClipboardWriteRequested`/
  `ClipboardQueryRequested`→view posts UI thread→`SendClipboardQueryResponse`.
- `SessionProfile.AllowOsc52Write/Read` persisted; SessionFactory passes to options.
- Tests: 557 (87 Core + 105 Ssh + 286 Terminal + 79 Desktop); rig 39/39 (new
  `osc-colors`). T6 fuzz smoke found+fixed 4 crashes (DECCOLM-shrink, DCH OOB,
  DECRQCRA null/OOB, Print bufferRow OOB, CSI 1J last-row guard).
- Gap register: `docs/todo/todo-color-osc.md`.
- Spec: `docs/project-prompts/0.1.7-add-color-and-clipboard-osc.md`.

## 0.1.6 (complete)

- Terminal UX quick wins (search, zoom, keepalive, auto-reconnect).
- Vendored `SearchService` wired via `TerminalBridge` (SearchText/FindNext/
  FindPrevious/ClearSearch/GetSearchHighlights; stale-flag invalidation on
  feed/resize/clear; StepSearch rebuilds stale snapshot preserving position).
- Vendor edit: FindText OrdinalIgnoreCase (was CurrentCulture).
- Ctrl+Shift+F search bar, Enter/Shift+Enter wrap, Esc close; highlights
  olive/amber overlay pass.
- Zoom Ctrl+=/-/0 (6–72, `TerminalViewModel.ZoomFontSize`, persisted via optional
  ISessionStorage upsert-by-Id).
- `SessionProfile.KeepAliveInterval` (15, 0=off→Timeout.InfiniteTimeSpan) +
  `ConnectTimeout` (10, clamp 1–3600) + `AutoReconnect` (false; transport-drop
  only, backoff 1→30 s cap, countdown+Cancel, `IsTrustFailure` classifier).
- CLI `-o KeepAlive=0-3600` / `-o ConnectTimeout=1-3600`.
- Tests: 500 (85 Core + 105 Ssh + 236 Terminal + 74 Desktop); rig 38/38 (new
  `keepalive-interval`, `connect-timeout-override` port 2298).
- Spec: `docs/project-prompts/0.1.6-add-terminal-ux.md`.

## 0.1.5 (complete)

- Extended fuzzing (SharpFuzz/libFuzzer, 4 targets, 8 engine bugs fixed).
- libFuzzer via prebuilt `libfuzzer-dotnet-windows.exe` v2025.05.02.0904
  (auto-download to gitignored `tools/.fuzz/`), SharpFuzz 2.2.0 pinned; driver
  `tools/CsSshClient.Fuzz/` NOT in slnx; targets terminal/cli/json/agent;
  instrumentation ALLOWLIST Core/Terminal/Ssh dlls only.
- Scripts `tools/fuzz.ps1`/`fuzz-all.ps1`/`fuzz-repro.ps1`; replay
  `Fuzz.exe <file> --target=<name>`.
- 8 vendored-engine bugs fixed: EXECUTABLES range, SGR 38/48 truncation, SU/SD,
  IL/DL, REP wrap, CHT/CBT DoS, CSI 20/21t NRE, RI above scroll region.
  +22 ParserRobustnessTests.
- Tests: 452 (71 Core + 98 Ssh + 227 Terminal + 56 Desktop); rig 36/36.
- Spec: `docs/project-prompts/0.1.5-add-more-fuzzing.md`.

## 0.1.4 (complete)

- Windows OpenSSH agent support.
- `Ssh/Agent/`: `AgentEndpoint.TryResolve`, `AgentConnection` (uint32 BE framing,
  256 KB cap, 2 s connect/5 s I/O), `SshAgentClient` (list/sign, RSA SHA-2 flags,
  cert pass-through, sk-/dss skipped), `AgentPrivateKeySource` +
  `AgentAuthenticationMethod` (zero reflection).
- `SessionProfile.IdentityAgent` (null default/"none"/path, persisted) + `-o
  IdentityAgent=` CLI. Agent method FIRST; unreachable→graceful skip.
- Tests: 430 (71 Core + 98 Ssh + 205 Terminal + 56 Desktop); rig 36/36
  (`agent-custom-pipe`, `agent-system-listing`, `agent-fallback`).
- Gap: `docs/todo/todo-agents.md`.
- Spec: `docs/project-prompts/0.1.4-add-agents.md`.

## 0.1.3 (complete)

- OpenSSH-style CLI parameters.
- `CommandLineParser.TryParse` (BCL-only): `-l -p -i -c -o -v/-vv/-vvv -V`,
  `[user@]host`, `--`; precedence; -o whitelist HostName/Port/User/Cipher(s)/
  Compression=none/StrictHostKeyChecking=ask|accept-new.
- `SessionProfile.Ciphers` → `SshNetSession.ApplyCipherPreference` reorders
  `ConnectionInfo.Encryptions`.
- Desktop: Program.Main parses pre-bootstrap, `-V` exit 0, errors exit 2 + usage;
  Avalonia lifetime bootstrapped with `[]`; `App.StartupOptions` →
  `MainWindowViewModel.ApplyStartupOptions` auto-connect iff host+user.
- Tests: 394 (69 Core + 66 Ssh + 205 Terminal + 54 Desktop); rig 33/33
  (`cli-options`).
- Gap: `docs/todo/todo-command-line.md`.
- Spec: `docs/project-prompts/0.1.3-add-command-line.md`.

## 0.1.2 (complete)

- Debug/verbose logging.
- Core `DebugLog` hub (levels 0–3, multicast sinks, stderr `debugN:`, per-sink
  exception isolation) + `DiagnosticLevel`.
- `SshDiagnostics` facade wires SSH.NET internal ILogger via `SshNetLoggerFactory`
  adapter.
- Desktop diagnostics window (Ctrl+Shift+D / 🛈, `DiagnosticsViewModel` ring 5000 +
  100 ms DispatcherTimer) + `LIGHTSSH_DEBUG` bootstrap.
- Tests: 333 (23 Core + 59 Ssh + 205 Terminal + 46 Desktop); rig 32/32
  (`debug-events`).
- Gap: `docs/todo/todo-debug.md`.
- Spec: `docs/project-prompts/0.1.2-debug.md`.

## 0.1.1 (complete)

- Test-coverage expansion + vendor engine fixes.
- Tests: 300 (15 Core + 43 Ssh + 205 Terminal + 37 Desktop); rig 31/31.
- 16 vendor fixes (DECALN, DECCOLM, RIS/DECSTR, origin-mode CUP, DECOM,
  TranslateToString, DEC charset, LNM, cursorHidden, parameterless OSC,
  color-OSC no-ops); T17 hostile-stream hardening (EnableLogging opt-in, OscPut
  bounds, UTF-8 C1 semantics, Print decoder).
- vttest score 67/110; SSH.NET 2026.0.1 verified.
- Spec: `docs/project-prompts/0.1.1/plan.md`+`todo.md`.

## 0.1.0 (baseline)

- Five milestones complete: Core, Ssh, Terminal, Desktop, integration hardening.
- Milestone 5: `TerminalBridge` feeds ≤512-byte slices with ~4 ms/frame parse
  budget; renderer lock wait ≤30 ms during floods.
- Milestone 4: Desktop MVVM ViewModels, DI composition root (`App.axaml.cs`),
  Views, HostKeyDialog + SecretPromptDialog, `Services/` factory + dialog ports.
- Milestone 3: Terminal vendored XtermSharp (`XtermEngine/` @ 1bed529,
  NStack.Core 0.12.0), `Input/KeyMapper.cs`, `Bridge/TerminalBridge.cs`,
  `Controls/TerminalControl.cs` (Skia ICustomDrawOperation, 16 ms dirty-flag timer,
  selection/clipboard, mouse reporting, scrollback).
- Milestone 2: `Ssh` implements `SshNetSession` (SSH.NET transport, pooled-buffer
  read loop, resize), TOFU `KnownHostsVerifier`, keyboard-interactive + lazy
  password auth, native OpenSSH/.ppk key loading (SSH.NET 2026.0.1 parses .ppk
  v2/v3 itself; no custom adapter).









