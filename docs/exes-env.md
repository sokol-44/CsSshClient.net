1.
Executables invoked

git — status, log, add, commit, diff --check (pre-commit hook tools/hooks/Normalize-LineEndings.ps1 ran via pwsh)
pwsh — dev.ps1 help/list/error/clean/test/parity smoke; Parser::ParseFile checks; version check
just — --version, --list, help-form comparisons, clean, dev passthrough
dotnet — build LightSshClient.slnx -c Debug, test LightSshClient.slnx --no-build
Not invoked: bun, winget, cargo, apt, dnf, wsl
PowerShell cmdlets used inside pwsh: Get-Content, Set-Content, New-Item, Test-Path, Resolve-Path, Remove-Item, Get-ChildItem, Select-Object, Where-Object, Select-String, Out-String, Measure-Object, ConvertFrom-Json, Get-Command, [Parser]::ParseFile.

Environment data needed

Repo: C:\cygwin64\home\msokolowski\git\LightSshClient, branch master, HEAD 894fb4b
Tools: pwsh 7.6.10, just 1.59.0, .NET SDK 10.0.404 / net10.0; bun 1.4.5 at D:\Users\msokolowski\.bun\bin (not used)
Temp workspace: D:\Users\msokolowski\AppData\Local\Temp\opencode (just-probe*.just, test-groups-list.md, test-results-desktop-cli.md, parity-report.md)
Scanned env names: LIGHTSSH_DEBUG, RIG_DEBUG, SSH_AUTH_SOCK (value omitted), DOTNET_ROOT, DOTNET_CLI_TELEMETRY_OPTOUT, DOTNET_NOLOGO, NUGET_PACKAGES, HTTP_PROXY/HTTPS_PROXY/ALL_PROXY/NO_PROXY (credentials redacted), HOME, USERPROFILE, PATH, SHELL, PSModulePath, WSL_DISTRO_NAME, WSL_INTEROP, DISPLAY, XDG_RUNTIME_DIR
Config sources: tools/test-groups.json 15 groups; tools/fuzz-targets.json 5 targets; tools/fuzz-config.json defaults seconds=60, max_len=65536
Verification numbers: build 0 warnings/0 errors; tests 644 (Core 87 / Ssh 105 / Terminal 373 / Desktop 79); 22 .ps1 files parse clean; 25 just recipes
MCP consulted: DeepWiki casey/just, dotnet/diagnostics; Microsoft Learn Show-Markdown, PowerShell-on-Debian, dotnet-trace. Serena memory store absent.
2.
exe called (this session)

Direct: pwsh, dotnet, git, just.
Via dev.ps1 / scripts: dotnet publish|build|test|format, roslynator.exe (%USERPROFILE%\.dotnet\tools), LightSshClient.Desktop.exe -V, child pwsh processes (Invoke-PwshFile).
Not called (campaigns excluded by non-goals): sharpfuzz, libfuzzer-dotnet-windows.exe, dotnet-trace|counters|gcdump|dump, PerfView.exe, pandoc, Fuzz.exe.
environment data needed

OS/shell: Windows (win32), PowerShell 7 (pwsh, -NoProfile -File / -Command).
Repo: C:\cygwin64\home\msokolowski\git\LightSshClient (cwd = repo root, git repo, branch master, core.hooksPath=tools/hooks, CRLF pre-commit hook).
SDK/build: .NET 10 SDK 10.0.404, net10.0, LightSshClient.slnx, TreatWarningsAsErrors=true, RID win-x64.
PATH/fallbacks: dotnet, git, just (1.59.0) on PATH; global .NET tools NOT on PATH → %USERPROFILE%\.dotnet\tools (Roslynator CLI 1.0.1); Bun 1.4.5 at D:\Users\msokolowski\.bun\bin.
Test stack: xUnit v3 3.2.2, Avalonia.Headless.XUnit 12.1.6; no CI/linter.
Dev-only versions: SharpFuzz 2.2.0, libFuzzer-dotnet v2025.05.02.0904 (auto-download tools/.fuzz), BDN 0.15.8, PerfView 4.0.2, pandoc 3.14, SpeedScope 1.25.0.
Temp/scratch: D:\Users\msokolowski\AppData\Local\Temp\opencode (generator script); gitignored tools/.{fuzz,profile,bench,analysis,parity}/.
Env vars observed by tooling: LIGHTSSH_DEBUG, SSH_AUTH_SOCK, DOTNET_CLI_TELEMETRY_OPTOUT, DOTNET_NOLOGO, PERFVIEW_EXE; git identity configured (commits succeeded).
3.
Executables called (session)
pwsh — shell host for all shell calls (cmdlets: Get-ChildItem, Get-Content, Select-String, Compare-Object, Resolve-Path, Remove-Item, [System.IO.File]::ReadAllText/WriteAllText, regex).
git — status, log, diff, diff --check, add, commit, config core.hooksPath.
dotnet — build LightSshClient.slnx -c Debug; test LightSshClient.slnx --no-build; publish inside fuzz scripts.
sharpfuzz CLI 2.2.0 — instrumentation (invoked by tools/fuzz.ps1).
libfuzzer-dotnet-windows.exe v2025.05.02.0904 — fuzz engine (via tools/fuzz.ps1).
Fuzz.exe — SharpFuzz driver for campaigns + replay (tools/fuzz-repro.ps1).
Scripts run: tools/fuzz.ps1, tools/fuzz-all.ps1 -Seconds 1200, tools/fuzz-repro.ps1, tools/dev.ps1 fuzz.
Not called: just, bun/npm, MCP tools (deepwiki/context7 queried only in earlier research gate per prompt).
Environment data needed
Repo: C:\cygwin64\home\msokolowski\git\LightSshClient, branch master, HEAD fdbe23b (session commits 0561dad, e9589a2, fdbe23b; prior HEAD 67dfa0d; instrumented-source commit e2f2e45).
OS/shell: Windows (win32), PowerShell 7.3+ (ConvertFrom-Json -AsHashtable requirement); date 2026-11-27.
SDK: .NET 10, net10.0, solution LightSshClient.slnx, Directory.Build.props TreatWarningsAsErrors=true (Terminal overrides false for vendor noise).
Fuzz toolchain: SharpFuzz 2.2.0 (global tool + package); prebuilt libfuzzer-dotnet-windows.exe auto-downloaded to gitignored tools/.fuzz/; driver project tools/LightSshClient.Fuzz NOT in .slnx; replay syntax Fuzz.exe <file> --target=<name> (file FIRST).
Fuzz config: tools/fuzz-config.json, tools/fuzz-targets.json, tools/fuzz.dict, tools/fuzz-seeds/**; precedence CLI > per-target > global > script default; instrumentation allowlist Core/Ssh/Terminal DLLs only (vendored XtermEngine included).
Fuzz outputs: tools/.fuzz/campaign-<target>.log, tools/.fuzz/runs/<ts>-<target>/findings-for-agent.md, tools/fuzz-findings/** (gitignored).
Git hygiene: core.hooksPath=tools/hooks, hook tools/hooks/pre-commit + Normalize-LineEndings.ps1; .gitattributes * text=auto eol=crlf with byte-exact exclusions (fuzz seeds/findings, XtermEngine, binaries).
Test baseline: 641 total — Core 87 / Ssh 104-105 / Terminal 373 / Desktop 79; pre-existing failure Putty083_SilentServer_TimesOutBounded.
Harness temp: D:\Users\msokolowski\AppData\Local\Temp\opencode (pre-created, approved). No CI.
Optional env vars for other workflows (not used here): LIGHTSSH_DEBUG=1|2|3, RIG_DEBUG=1|2|3, SSH_AUTH_SOCK.
4.
Executables / tools called (this session)

pwsh 7.6.10 — all shell commands; tools/*.ps1 wrappers; temp scripts (/tmp/write-seeds.ps1, /tmp/repro-all.ps1, /tmp/exitcode-*.ps1).
dotnet — build LightSshClient.slnx -c Debug, test --no-build, fuzz-driver build/publish/replay (.dll + .exe).
libfuzzer-dotnet-windows.exe — 5×60 s campaigns + 600 s terminal gate (tools/.fuzz/).
LightSshClient.Fuzz.exe — replay/campaign child; invocation <exe> <input> --target=<name> (file FIRST).
sharpfuzz.exe (SharpFuzz.CommandLine 2.2.0) — assembly instrumentation inside fuzz.ps1.
git — status/diff/add/commit/log.
Invoke-ScriptAnalyzer (PSScriptAnalyzer 1.25.0) — script lint.
Get-Process/Stop-Process — orphan fuzzer/driver cleanup.
Environment data needed

Platform Windows (win32); cwd C:\cygwin64\home\msokolowski\git\LightSshClient.
No bash utilities (tail/find/cat/head) → PowerShell cmdlets only.
Temp scripts: C:\tmp (/tmp); approved temp D:\Users\msokolowski\AppData\Local\Temp\opencode.
.NET 10 SDK 10.0.404, net10.0, TreatWarningsAsErrors=true; solution file LightSshClient.slnx (not .sln).
Global dotnet tools at %USERPROFILE%\.dotnet\tools (not on PATH): sharpfuzz.exe; dotnet-counters/trace/gcdump/dump 10.0.750501.
Fuzz pins: SharpFuzz 2.2.0; libFuzzer v2025.05.02.0904 (tools/.fuzz/libfuzzer-dotnet-windows.exe, auto-download from GitHub release).
$PSNativeCommandArgumentPassing = 'Windows' (set in fuzz.ps1) for libFuzzer -flag=value quoting; dict via native -dict=FILE; seeds/corpus in tools/fuzz-seeds/<target>/, tools/fuzz-corpus/<target>/.
Config: tools/fuzz-config.json (v1), tools/fuzz-targets.json (v1; 5 enabled targets, CLI > per-target > global > default).
Logs/artifacts: tools/.fuzz/campaign-*.log, .fuzz/runs/*, tools/fuzz-findings/<target>/ (gitignored).
Git: branch master; no CI; last commits d5e98ba–1873430
5.
EXES / tools called this session
git — log --oneline -12, show -s --format (8b1faf6, HEAD f7e47f6)
PowerShell cmdlets — Format-Hex, Get-ChildItem, Get-Item, Test-Path, Select-Object, Where-Object, Join-Path
File tools — read, grep (no write, no edit)
MCP — deepwiki (flag/config verification), microsoft-learn (ConvertFrom-Json -AsHashtable, JSON comments)
NOT run: dotnet build, dotnet test, fuzz.ps1, fuzz-repro.ps1 (only their source was read)
ENV data needed
cwd / workspace: C:\cygwin64\home\msokolowski\git\LightSshClient; git repo: yes
Platform: win32; shell: pwsh
Temp: D:\Users\msokolowski\AppData\Local\Temp\opencode
Date: Fri Nov 27 2026 (campaigns audited: 2026-11-26)
.NET 10 SDK, net10.0, TreatWarningsAsErrors=true; solution LightSshClient.slnx
Bun 1.4.5 @ D:\Users\msokolowski\.bun\bin (use bun/bunx, not npm/npx)
Fuzz: SharpFuzz 2.2.0; tools/.fuzz/libfuzzer-dotnet-windows.exe v2025.05.02.0904; publishes tools/.fuzz/publish-{terminal,cli,json,agent} (DLLs 19:02–19:42, pre-fix)
Global dotnet tools (not on PATH): %USERPROFILE%\.dotnet\tools — dotnet-trace/counters/gcdump/dump; Roslynator.DotNet.Cli 1.0.1
PuTTY: C:\Program Files\Internet\PuTTY (never puttygen.exe --version — GUI hang)
xUnit v3 3.2.2 (not 4.x); Avalonia.Headless.XUnit 12.1.6; SSH.NET 2026.0.1; Avalonia 12.1.6
Key refs: fix commit 8b1faf6 @ 20:21:47; HEAD f7e47f6 @ 20:46:38; crash artifact crash-2e7d8ff657aa29aa0602e79afb57e326497b886b (19 B) gitignored under tools/.fuzz/runs/**
6.
Executables called (successful)

git — status/log/diff/config/ls-files/add/reset/checkout/check-attr/cat-file/show/stash/commit/amend
pwsh — tools/dev.ps1 install-hooks; tools/hooks/Normalize-LineEndings.ps1
dotnet — build LightSshClient.slnx -c Debug; test ... --no-build (full + filtered)
Attempted, not found (no-op)

python3, grep, sed, wc, nl, Tail, cat (used as PowerShell alias only)
Environment data used

OS/platform: win32, Windows; shell: pwsh
CWD/workspace: C:\cygwin64\home\msokolowski\git\LightSshClient
Preferred temp: D:\Users\msokolowski\AppData\Local\Temp\opencode
Repo: git, branch master, solution LightSshClient.slnx, HEAD f7e47f6
Git config: core.autocrlf=true, core.eol unset, core.filemode=false, core.hooksPath=tools/hooks
Toolchain: .NET 10 SDK 10.0.404, net10.0, TreatWarningsAsErrors=true; xUnit v3 3.2.2; Avalonia 12.1.6; SSH.NET 2026.0.1
Global tools not on shell PATH: Roslynator.DotNet.Cli 1.0.1; dotnet diagnostic tools at %USERPROFILE%\.dotnet\tools
Bun 1.4.5 at D:\Users\msokolowski\.bun\bin (not used); no npm/npx
PuTTY at C:\Program Files\Internet\PuTTY (not used)
7.
Exes called this session: pwsh, dotnet, git (all via the parity script).

Env data collected/needed:

.NET SDKs/runtimes, global .NET tools, git + PowerShell versions
TargetFrameworks, NuGet PackageReferences
Env vars: LIGHTSSH_DEBUG, SSH_AUTH_SOCK, DOTNET_CLI_TELEMETRY_OPTOUT, DOTNET_NOLOGO
RepoRoot (input)
8.
Executables / commands actually invoked in this session (via shell, pwsh):

Remove-Item (with -Force, -Recurse)
Select-String
Get-ChildItem, ls
Get-Content
Test-Path
cd (Set-Location)
grep — attempted once, failed (not a PowerShell cmdlet on this host)
MCP tools called (via execute):

tools.deepwiki.ask_wiki_question
tools["microsoft-learn"].microsoft_docs_search
tools.context7.resolve-library-id, tools.context7.query-docs
tools.opencode.list_mcp_resources, tools.opencode.list_mcp_events
search (Code Mode tool discovery)
Other harness tools used:

webfetch (https://docs.devin.ai/work-with-devin/deepwiki-mcp)
skill (opencode)
read, write, edit, grep, glob, shell, execute
Environment data needed / present:

Working dir + workspace root: C:\cygwin64\home\msokolowski\git\LightSshClient (git repo: yes)
Platform: win32; shell: pwsh; date: Fri Nov 27 2026
Preferred temp: D:\Users\msokolowski\AppData\Local\Temp\opencode (pre-created, approved)
Global config: D:\Users\msokolowski\.config\opencode\AGENTS.md
Serena memory: .serena/memories/ (filesystem convention, not an MCP tool)
Bun 1.4.5 at D:\Users\msokolowski\.bun\bin (on PATH)
Connected MCP servers: context7, deepwiki, microsoft-learn, opencode (serena not connected)
DeepWiki remote: https://mcp.deepwiki.com/mcp
Solution: LightSshClient.slnx; .NET 10 SDK / net10.0
Referenced but not invoked: dotnet, git, just, pandoc, puttygen, dotnet-trace/dump, PerfView, fuzz tools, %USERPROFILE%\.dotnet\tools, PuTTY at C:\Program Files\Internet\PuTTY
9.
executables called (this session)
git — status --short, add -A, commit, commit --amend (×2)
pwsh (shell) — cmdlets: Get-ChildItem, Select-String, cd (built-in)
Environment data used/needed
cwd: C:\cygwin64\home\msokolowski\git\LightSshClient (git repo, branch master)
shell: PowerShell (pwsh), Windows/win32
session temp: D:\Users\msokolowski\AppData\Local\Temp\opencode
toolchain: .NET 10 SDK / net10.0; solution LightSshClient.slnx
Bun 1.4.5: D:\Users\msokolowski\.bun\bin (no JS/TS ops this session)
global tools off PATH: Roslynator CLI, dotnet-trace/counters/gcdump/dump (→ %USERPROFILE%\.dotnet\tools)
10.
exe_called:

pwsh.exe — dev.ps1 / fuzz.ps1 / analyze.ps1 / format-check.ps1; recursive Invoke-PwshFile
dotnet.exe — build/publish/test/run/format; RigProbe run; SDK 10.0.404
git.exe — status/log/diff/check-ignore
winget.exe — Casey.Just install query
just.exe — 1.59.0; --version/--list/recipes
sharpfuzz.exe — 2.2.0; instrument Core/Terminal/Ssh DLLs
libfuzzer-dotnet-windows.exe — v2025.05.02.0904; campaigns
LightSshClient.Fuzz.exe — libFuzzer target child
LightSshClient.Desktop.exe — apphost -V launch check
dotnet-trace.exe / dotnet-counters.exe / dotnet-gcdump.exe / dotnet-dump.exe — profile capture + reports
PerfView.exe — 4.0.2; /NoGui UserCommand GCStats <trace>
roslynator.exe — 1.0.1; analyze Gate
not_called: pandoc.exe, speedscope.exe, puttygen.exe
env_data:

repo_root: C:\cygwin64\home\msokolowski\git\LightSshClient
os: Windows 10 10.0.19045.7846/22H2; CPU i7-4600M
shell: pwsh 7.6.10
dotnet: C:\Program Files\dotnet\dotnet.exe; SDK 10.0.404; runtime .NET 10.0.15
USERPROFILE: D:\Users\msokolowski
PATH_key_dirs: D:\Users\msokolowski.bun\bin; D:\Users\msokolowski\AppData\Local\Microsoft\WindowsApps; C:\Program Files\dotnet
global_tools_fallback: D:\Users\msokolowski.dotnet\tools{sharpfuzz,roslynator,dotnet-trace,dotnet-counters,dotnet-gcdump,dotnet-dump}.exe
just: D:\Users\msokolowski\AppData\Local\Microsoft\WindowsApps\just.exe; source package D:\Users\msokolowski\AppData\Local\Microsoft\WinGet\Packages\Casey.Just_Microsoft.Winget.Source_8wekyb3d8bbwe\just.exe
winget: D:\Users\msokolowski\AppData\Local\Microsoft\WindowsApps\winget.exe
fuzz_engine: tools/.fuzz/libfuzzer-dotnet-windows.exe; corpora tools/fuzz-seeds, tools/fuzz-corpus; findings tools/fuzz-findings (21 files, gitignored/untracked)
perfview: tools/.profile/perfview/PerfView.exe; override $env:PERFVIEW_EXE
release_dirs: release/debug, release/prod; exe basename LightSshClient.Desktop.exe (LightSshClient.exe absent)
run_dirs: tools/.fuzz/runs/-; tools/.profile/runs/--; tools/.bench/runs/; tools/.analysis/runs/-; logs tools/.analysis/logs
versions: SharpFuzz 2.2.0; libFuzzer 2025.05.02.0904; BDN 0.15.8; Roslynator CLI 1.0.1 / Analyzers 5.0.1; PerfView 4.0.2; just 1.59.0; pandoc 3.14; SpeedScope 1.25.0; xUnit v3 3.2.2
gotchas: fuzz $PSNativeCommandArgumentPassing='Windows'; replay Fuzz.exe <file> --target=<name>; dump collect pauses target; PerfView qualifiers first; analyze --projects one flag + multiple values; format --verify-no-changes; just recipe args positional (just analyze Gate, not mode=Gate); clean hard excludes fuzz-seeds/fuzz-corpus/fuzz-findings/perfview/libfuzzer/BenchmarkDotNet.Artifacts.
11.
EXE/tool calls (actual): pwsh (shell) → ls, echo, git check-ignore, git ls-files, Get-ChildItem, New-Item, Copy-Item, Get-Content, Select-String, Set-Content, Measure-Object, grep (failed: not recognized); DeepWiki MCP ask_wiki_question ×4 (casey/just, dotnet/diagnostics, dotnet/BenchmarkDotNet, dotnet/roslynator) via execute. File ops: read, glob, grep, write, edit. No dotnet/just/winget executed.
Env: cwd C:\cygwin64\home\msokolowski\git\LightSshClient; temp D:\Users\msokolowski\AppData\Local\Temp\opencode; platform win32; shell pwsh; session date 2026-11-24 → 2026-11-27; $LASTEXITCODE used in one check.
Repo env facts: .gitignore lines 61/25/488/491/494 (BenchmarkDotNet.Artifacts/, [Rr]elease/, tools/fuzz-findings/, tools/.profile/, tools/.analysis/); git ls-files tools/fuzz-findings = 0; pre-existing modified docs/0.1.21-add-static-analysis-and-formatting.md (untouched).
Versions referenced from docs (not executed): SDK/net10.0 10.0.404, SharpFuzz 2.2.0, libFuzzer 2025.05.02.0904, BDN 0.15.8, Roslynator CLI 1.0.1, PerfView 4.0.2, pandoc 3.14, just 1.59.0, xUnit v3 3.2.2.
Files: docs/0.1.22-add-dev-commands.md, docs/prompt/0.1.22/0.1.22-add-dev-commands.md.
12.
EXE / commands invoked

git.exe — status, add, commit, log, diff
dotnet.exe — build LightSshClient.slnx -c Debug, test ... --no-build, tool list -g, format --version, run --project tools/RigProbe/RigProbe.csproj -c Debug
roslynator.exe — %USERPROFILE%\.dotnet\tools\roslynator.exe analyze ... (Triage + Gate); bare roslynator --version failed (off PATH)
pwsh.exe — harness shell + -NoProfile -File tools/analyze.ps1 / tools/format-check.ps1
PowerShell built-ins used: Get-Content, Set-Content, Select-String, Get-ChildItem, Remove-Item, Tee-Object, Get-Command, Join-Path, Test-Path, Push-Location, Pop-Location, Write-Host, Get-Date
Non-exe tool calls: webfetch (Roslynator CLI docs, NuGet flat index), MCP deepwiki, MCP context7
Environment data needed

Repo root: C:\cygwin64\home\msokolowski\git\LightSshClient; branch master; OS Windows; shell pwsh
%USERPROFILE% = D:\Users\msokolowski; global tools dir D:\Users\msokolowski\.dotnet\tools NOT on PATH → resolve explicitly
Global tools: roslynator.dotnet.cli 1.0.1, sharpfuzz.commandline 2.2.0, dotnet-{trace,counters,gcdump,dump} 10.0.750501, dotnet-outdated 4.9.0, ilspycmd 11.2.0.10050
SDK: .NET 10.0.404 (10.0.404-servicing.26529.119+2ab2854867733112c84ac12c4273d7970ac3afdf); dotnet format SDK-integrated; Roslynator.Analyzers 5.0.1 (NuGet, PrivateAssets=all)
Solution file LightSshClient.slnx (not .sln); TreatWarningsAsErrors=true, Terminal overrides false + NoWarn
Temp/artifact paths: D:\Users\msokolowski\AppData\Local\Temp\opencode, gitignored tools/.analysis/, tools/.profile/, tools/.fuzz/, BenchmarkDotNet.Artifacts/
CLI quirks: pwsh -File array params need comma-separated literal; Roslynator --projects takes multiple values after one flag (repeat = error); CLI exit 1 includes hidden diagnostics; --include/--exclude folder paths need trailing separators; tool messages localized Polish → match by diagnostic ID
MCP refs: DeepWiki dotnet/roslynator (JosefPihrt/Roslynator has no index), dotnet/format, dotnet/BenchmarkDotNet; context7 /dotnet/roslynator; Serena memory path .serena/memories/ (MCP unavailable this session)
Rig: sshd 192.168.0.12, user/pass testbash/testbash; 39 scenarios, exit code = failure count
Post-session repo state (per updated AGENTS): version in progress 0.1.29; docs moved to docs/project-prompts/ + docs/todo/; scripts relocated to tools/dev-lib/ — paths listed above are those used during 0.1.21 work
13.
EXE / commands invoked (2026-11-27, agent-SSH verification)
ssh.exe — C:\Windows\System32\OpenSSH\ssh.exe (NOT on PATH); agent-only login pwshdotnet@192.168.0.12 with BatchMode=yes/PasswordAuthentication=no/KbdInteractiveAuthentication=no, exit 0
ssh-add.exe — -l (read-only, 3 identities, no GUI hang; adding keys may hang on KeeAgent confirmation)
ssh-keygen.exe — -F 192.168.0.12 (host already trusted, StrictHostKeyChecking=yes safe)
pwsh.exe — harness shell; remote command executed in PowerShell Core 7.7.0
Environment/tool facts
Agent identity accepted: msokolowski@WAW-MS ED25519 SHA256:+SNpkNtLVduQkXOZ2x4gIcsH6Wdrj1tp510Zqxydpu4; no -i, no password prompt
pwshdotnet: /etc/passwd shell /usr/bin/pwsh; $PSHOME=/opt/microsoft/powershell/7; home /home/pwshdotnet; uid 1004
Local rig keys %TEMP%\rig-keys (id_ed25519, id_rsa, id_ecdsa, id_ed25519.ppk) NOT needed for agent login
RigProbe default IdentityAgent="none" is deliberate; system agent works with plain ssh.exe
Findings persisted: .serena/memories/test_environment.md, docs/references.md §OpenSSH sshd (test server)
14.
EXE / commands invoked (2026-11-27, linux-parity probe on rig via agent SSH)
ssh.exe — pwshdotnet@192.168.0.12, remote pwsh -c probes (Get-Command/--version, dotnet --list-*, dotnet tool list -g, dpkg-query, Get-Content /etc/os-release)
Remote tools PRESENT: pwsh 7.7.0, dotnet SDK 10.0.404/runtime 10.0.15, git 2.47.3, pandoc 3.1.11.1, apt-get 3.0.4, Debian 13 trixie + all checklist X11/font libs
Remote global dotnet tools (in ~/.dotnet/tools, NOT on PATH): trace/counters/gcdump/dump 10.0.750501, outdated 4.9.0, roslynator 1.0.1, sharpfuzz 2.3.0, ilspycmd 11.2.0.10050 (shim: CPU ISA level too low)
Remote MISSING: just, bun, cargo, dnf, wsl, speedscope, standalone dotnet-* shims; ~/.bun/bin, ~/.local/bin, ~/.cargo/bin absent
Remote env: HOME/PATH/SHELL/PSModulePath/XDG_RUNTIME_DIR set; SSH_AUTH_SOCK + LIGHTSSH_DEBUG/RIG_DEBUG/DOTNET_*/NUGET_PACKAGES/proxies unset
PS config: profile /home/pwshdotnet/.config/powershell/Microsoft.PowerShell_profile.ps1; no powershell.config.json; 3 experimental features (all off); config cannot set PATH
Findings persisted: .serena/memories/test_environment.md §linux-parity tool inventory ON RIG, docs/references.md §OpenSSH sshd
15.
EXE / commands invoked (2026-11-29, rig account setup)
ssh.exe/scp.exe — agent auth to pwshdotnet@192.168.0.12; uploaded 3 PowerShell config/profile files + git bundle + 3 knowledge docs
git.exe — bundle create master (1.17 MB, HEAD 894fb4b) on host; git clone bundle to ~/git/LightSshClient on rig
Remote pwsh — Install-PSResource PSScriptAnalyzer 1.25.0 (user scope), bun add -g speedscope 1.25.0, bunx symlink, dev.ps1 linux-parity verification
Account state after: PATH via profile includes ~/.dotnet/tools, ~/.bun/bin, ~/.local/bin, nvm bin; just 1.40.0, bun/bunx 1.4.5, speedscope 1.25.0, PSScriptAnalyzer 1.25.0, dotnet-* 10.0.750501 resolvable
Still absent: cargo, dnf, wsl (dnf/wsl impossible on Debian; cargo unused since just from apt)
Gotcha: PowerShell profile DOES load for ssh host 'command'; "$bin:$env:PATH" is a parse error, must use "${bin}:$env:PATH"
Findings persisted: .serena/memories/test_environment.md §Rig account setup APPLIED, docs/references.md §OpenSSH sshd
16.
EXE / commands invoked (2026-11-29, rig account final verification)
Remote pwsh — dev.ps1 install-hooks (core.hooksPath=tools/hooks), just --summary (25 recipes), dotnet build LightSshClient.slnx -c Debug (0 warnings/0 errors, 2m26s)
Remote dotnet — sharpfuzz.commandline temporarily 2.2.0 then RESTORED to 2.3.0 per user directive: never downgrade anything
Final gaps (not blockers): cargo absent; just 1.40.0 vs Win 1.59.0; pandoc 3.1.11.1 vs 3.14; ilspycmd shim "CPU ISA level is lower than required"; no SSH_AUTH_SOCK on remote
Findings persisted: .serena/memories/global-rule.md §Version directive, .serena/memories/test_environment.md §Rig account setup APPLIED
