# Linux development environment

Dev-tooling only: how to build, test and profile C#sshClient.net on Linux
(Debian 13 "Trixie" primary, Fedora notes below), and how to consume the report
from [`dev.ps1 linux-parity`](dev-commands.md). No product behavior changes.
Commands were checked against Microsoft Learn (`Show-Markdown`, PowerShell on
Debian, `dotnet-trace`) and DeepWiki (`casey/just`, `dotnet/diagnostics`).

## Prerequisites — Debian 13 (root phase)

Use a normal (non-root) account for all daily work. Install base utilities and
the X11/font libraries required by Avalonia 12 / SkiaSharp:

```bash
sudo apt-get update
sudo apt-get install -y curl wget ca-certificates apt-transport-https git \
  libx11-6 libice6 libsm6 libfontconfig1 libxkbcommon0 libxkbcommon-x11-0 \
  libgl1 libxrandr2 libxrender1 libxi6 libxtst6 libfreetype6
```

Register the Microsoft package repository once, then install the .NET 10 SDK
and PowerShell 7:

```bash
# See https://learn.microsoft.com/dotnet/core/install/linux-debian and
# https://learn.microsoft.com/powershell/scripting/install/install-debian
sudo apt-get update && sudo apt-get install -y dotnet-sdk-10.0 powershell
pwsh --version
dotnet --list-sdks
```

The repo pins `net10.0`, `TreatWarningsAsErrors=true`; SDK 10.0.404 was used for
the recorded gates. Avoid mixing distro-provided and Microsoft .NET packages
(package-priority conflicts: `linux-package-mixup` on Microsoft Learn).

## Prerequisites — Fedora (root phase)

```bash
sudo dnf install -y curl wget git ca-certificates \
  libX11 libICE libSM fontconfig libxkbcommon libxkbcommon-x11 \
  mesa-libGL libXrandr libXrender libXi libXtst freetype
# Register packages.microsoft.com/config/fedora once, then:
sudo dnf install -y dotnet-sdk-10.0 powershell
```

Fedora tips: use `dnf` (not `apt`); SELinux may deny headless Avalonia/Skia
probes — inspect `ausearch -m avc` before changing enforcement; prefer a normal
user account for builds (sudo only for installs).

## PowerShell 7 setup (user phase)

`pwsh` replaces Windows PowerShell; the dev scripts target PowerShell 7.6.x.
Configuration paths follow XDG:

- profile: `~/.config/powershell/Microsoft.PowerShell_profile.ps1`
- modules: `~/.local/share/powershell/Modules`
- PSReadLine history: `~/.local/share/powershell/PSReadLine/ConsoleHost_history.txt`

Minimal profile (PATH for global tools and optional helpers, plus PSReadLine):

```powershell
# ~/.config/powershell/Microsoft.PowerShell_profile.ps1
$env:PATH += ":$HOME/.dotnet/tools:$HOME/.bun/bin:$HOME/.local/bin"
Set-PSReadLineOption -HistorySaveStyle SaveIncrementally
```

Set `LIGHTSSH_DEBUG=1|2|3` and `RIG_DEBUG=1|2|3` only when diagnosing; do not
copy `SSH_AUTH_SOCK`, `HTTP_PROXY` credentials or Windows named-pipe paths.
Persist safe variables in `~/.bashrc` (or the profile) manually. Do not change
the system default shell system-wide unless you want `pwsh` everywhere.

## just and other helper tools

`just` 1.59.0 can be installed via `cargo install just`, a GitHub release
binary, or the community install script; place it in `~/.local/bin`. Optional
helpers: `bun add -g speedscope` (flamegraphs; adds `~/.bun/bin`), `pandoc`
(PerfView GCStats HTML → Markdown when analysing captured files on Windows),
`cargo` (for `just`).

`dev.ps1 lint` needs PSScriptAnalyzer (install as user, no root; Linux-only
instruction — verified installed on the rig, not executed on Windows):

```bash
pwsh -NoProfile -Command 'Install-PSResource -Name PSScriptAnalyzer -Repository PSGallery -Scope CurrentUser -TrustRepository -Quiet'
```

Global .NET diagnostic tools (install as user, no root):

```bash
dotnet tool install -g dotnet-trace
dotnet tool install -g dotnet-counters
dotnet tool install -g dotnet-gcdump
dotnet tool install -g dotnet-dump
```

The dev wrappers resolve these from `PATH` with a fallback to
`$HOME/.dotnet/tools`. Keep `~/.dotnet/tools` on `PATH` in both bash and pwsh.

## Daily build, test and dev commands

All gates work on Linux; `tools/dev.ps1` and `just` are cross-platform:

```bash
dotnet build CsSshClient.slnx -c Debug
dotnet test CsSshClient.slnx --no-build
pwsh -NoProfile -File tools/dev.ps1            # general help
just --list                                    # recipe catalog
just dev test -ListGroups                      # raw passthrough
```

The fuzz engine is platform-selected from `tools/fuzz-config.json` since 0.1.31:
Linux uses the native `libfuzzer-dotnet-debian` asset (release `v2025.05.02.0904`),
so `just fuzz` works on this host. The Windows asset is only a wine fallback and
is never launched silently as a PE. Wine is detected dynamically via
`wine --version`; without it the campaign emits an unsupported-on-Linux notice.
`dotnet build`/`dotnet test`, `clean`, `linux-parity`, help/enumeration and
`analyze`/`format` work natively. Publish RIDs from 0.1.15:
`linux-x64`, `linux-arm64` (plus `osx-*` build-verified only).

## Profiling on Linux (PerfView alternatives)

PerfView is Windows-only. Use the cross-platform `dotnet-*` tools under the
`profile` command (`-Mode trace|counters|gcdump|dump|all`) or directly:

```bash
dotnet-trace ps
dotnet-trace collect -p <pid> --profile cpu-sampling --duration 00:00:20 -o trace.nettrace
dotnet-trace convert trace.nettrace --format Speedscope
dotnet-counters collect -p <pid> --format csv -o counters.csv --refresh-interval 2
dotnet-gcdump collect -p <pid> -o heap.gcdump
```

`--format Speedscope` (case-insensitive) produces a file for
<https://www.speedscope.app>; the original `.nettrace` is preserved.
`dotnet-dump collect` briefly pauses the target — local/manual use only; use
`dotnet-gcdump` for automated captures. On Linux/macOS, `-p` and `-n` require
the target and the tool to share the same `TMPDIR`.

## WSL configuration

- Keep the repo on the Linux filesystem (ext4/virtiofs), not `/mnt/c`: faster builds, fewer CRLF surprises.
- `SSH_AUTH_SOCK` from Windows is a named pipe, not a Unix socket; start a Linux agent or forward explicitly (never copy the value verbatim).
- Windows-only PerfView/.exe profiling applies to Windows processes; use `dotnet-trace`/`dotnet-gcdump` inside WSL.
- GUI/Avalonia needs WSLg or a headless test path. Set `[interop] enabled=true` in `/etc/wsl.conf` only if Windows interop is required.
- The version-controlled pre-commit hook (`tools/hooks`) normalises first-party text to CRLF per `.gitattributes`; install it once with `pwsh tools/dev.ps1 install-hooks`.

## Using the `linux-parity` report

On the Windows host, run:

```powershell
pwsh -NoProfile -File tools/dev.ps1 linux-parity
# or: just linux-parity
```

The report is written to `tools/.parity/runs/<stamp>-linux-parity.md`
(gitignored); `-OutputPath <path>` overrides the destination. It contains:

1. Detected host state: host OS, SDKs, runtimes, global .NET tools, git,
   dev-tool availability (`pwsh`, `just`, `bun`, `pandoc`, `cargo`, `uv`,
   `dotnet-*`, `devskim`, `semgrep`, `opengrep`, `gitleaks`, `osv-scanner`,
   `lizard`, `jscpd`, `wine`, `gh`, `ssh`, `PSScriptAnalyzer`), target
   frameworks, NuGet package references, publish RIDs, dev-command catalog,
   test groups, fuzz targets/engine config and dev config presence.
2. A redacted environment scan (URL credentials and proxy query tokens masked,
   `SSH_AUTH_SOCK` value omitted) — use it to see which safe variables to
   recreate, never to copy values blindly. Probe output is sanitized and the
   report is UTF-8 without BOM or NUL bytes.
3. Debian 13 root/user installation checklist (0.2.35 tooling:
   `PSScriptAnalyzer`, `uv`/semgrep/opengrep/gitleaks/osv-scanner,
   `lizard`/`jscpd`, native `libfuzzer-dotnet-debian` with wine fallback),
   Fedora (`dnf`) quick checklist and WSL notes.

Work through the root phase first, then the user phase; verify with
`dotnet --info`, `pwsh --version`, `just --version` and the two gates above.
The report is a checklist, not a script: review every command for your distro
and privileges before running it.

Cross-references: [`dev-commands.md`](dev-commands.md) (authoritative command
and switch reference), [`README.md`](README.md), `docs/README.md`,
`docs/changelog.md`.
