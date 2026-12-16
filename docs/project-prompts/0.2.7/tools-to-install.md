# 0.2.7 Tools to install (Windows + Linux)

Purpose: tools useful/required for Linux test parity, diagnostics validation, and cross-platform smoke checks described in `plan.md` / work item `20261213-1206`.

Legend: **required** = needed for the planned gate/smoke; **recommended** = helpful for debug/evidence; **optional** = only for specific investigations.

## Windows (dev machine)

| Tool | Status | Purpose / notes |
|---|---|---|
| .NET SDK 10.0.x (matching repo/tooling) | required | Build/test/publish (`dotnet build/test/publish`). |
| PowerShell 7 (`pwsh`) | required | Runs `tools/dev.ps1` / repo scripts. |
| Git | required | Source control / worktrees. |
| OpenSSH client (`ssh`, `scp`; Windows OpenSSH) | required | Linux rig access, tunnels, remote commands/copy. |
| `just` (optional) | optional | Convenience wrapper if using existing `just` recipes. |
| ProcDump (`procdump.exe`/`procdump64.exe`, Sysinternals) | recommended | Windows native crash/hang dump capture checks (`-accepteula -h -e`) where used. Local install: `C:\Program Files (x86)\Tool\SysInternals\procdump64.exe` (see `CsSshClient.net/tools/tools-config.local.json`; top-repo mirror: `tools/tools-config.local.json`). |
| `dotnet-dump` (`dotnet tool install -g dotnet-dump`) | recommended | Managed dump/stack inspection; cross-platform fallback. |
| `dotnet-stack` (`dotnet tool install -g dotnet-stack`) | recommended | Live managed stack inspection without ptrace-heavy flow. Installed locally (`dotnet-stack 10.0.750501`). |
| ClrMD is library/NuGet (not separate install) | n/a | Used by app/tests; no system install needed. |
| ImageMagick 7 (`magick`) | optional | One-off reference glyph PNG generation/comparison during qA debugging. Local install: `C:\Program Files\ImageMagick-7.1.2-Q16-HDRI\magick.exe`. |
| `fc-match`/Fontconfig tools | n/a (Linux) | Windows uses DirectWrite; font fallback checks are Linux-side. |

Windows notes:
- Ensure `C:\Windows\System32\OpenSSH\` is available (this workspace uses full path when `ssh` is not on PATH).
- Do not export `DOTNET_DbgEnableMiniDump` in the parent test-runner shell; set per child process only.

## Linux (Debian rig / validation host)

| Tool / package | Status | Purpose / notes |
|---|---|---|
| .NET SDK 10.0.x | required | Build/test/publish on rig. |
| PowerShell 7 (`pwsh`) | required | Runs repo scripts/filtered test commands consistently. |
| Git | required | Pull/switch worktree for rig runs. |
| OpenSSH server/client (`sshd`, `ssh`) | required | Localhost/live SSH tests, RigProbe target, agent forwarding scenarios. |
| `libfontconfig1` | required | SkiaSharp native dependency / font resolution. |
| `libfreetype6` | required | Font rendering backend used by Skia/Fontconfig stack. |
| `fontconfig` (`fc-match`, `fc-list`) | required | Verify fallback font selection (qA glyph drift). |
| Fonts: `fonts-dejavu-core` (or equivalent monospace) | recommended | Baseline fallback visibility; tests should still bundle deterministic font. |
| `fonts-noto-core` / `fonts-noto-cjk` (as needed) | optional | Missing-glyph diagnostics for non-ASCII/CJK/box cases. |
| `ldd` (glibc/binutils) | required | Verify native Skia/native lib dependencies after publish. |
| `file` | recommended | Verify ELF/arch of published binaries (`linux-x64`/`linux-arm64` checks). |
| `procps` / `ps` / `kill` | required | Process inspection/cleanup during rig runs. |
| `coreutils` (`stat`, `chmod`, `ls`) | required | Verify dump/log permissions (`0600/0700`) and artifact checks. |
| `dbus-x11` / `dbus-user-session` (only for GUI smoke) | optional | Avoid DBus/portal clipboard issues in desktop smoke; not needed for headless tests. |
| `xvfb` (`xvfb-run`) | optional | Run non-headless X11 smoke on headless rig. |
| `xdg-utils` | optional | Desktop/open-folder behavior checks when relevant. |
| `dotnet-dump` global tool | recommended | Inspect managed dumps/cores. |
| `dotnet-stack` global tool | recommended | Live managed stack capture. |
| `gdb` / `lldb` | optional | Native crash/core inspection (only when needed). Installed on pwshdotnet rig. |
| `socat` | optional | Unix socket/agent transport debugging. |
| `strace` | optional | Syscall-level debugging for socket/file/permission issues. Installed on pwshdotnet rig. |
| `tcpdump` / `tshark` | optional | KEX/cancel/socket timing diagnosis (qB), use carefully (no secrets). Installed on pwshdotnet rig. |
| `shellcheck` | optional | Shell script linting for `tools/*.sh`. Installed on pwshdotnet rig. |
| ImageMagick (`magick`/`convert`) | optional | Reference glyph image generation/comparison. Installed on pwshdotnet rig. |

Linux install example (Debian/Ubuntu, adjust as needed):

```bash
sudo apt-get update
sudo apt-get install -y \
  openssh-client openssh-server \
  libfontconfig1 libfreetype6 fontconfig fonts-dejavu-core \
  binutils file procps coreutils \
  dbus-user-session xdg-utils xvfb

# optional
sudo apt-get install -y fonts-noto-core fonts-noto-cjk socat strace tcpdump imagemagick gdb
dotnet tool install -g dotnet-dump
dotnet tool install -g dotnet-stack
```

## Linux rig / environment checks (recommended before 0.2.7 validation)

```bash
dotnet --info
pwsh --version
fc-match monospace
fc-match "DejaVu Sans Mono"
ldd --version
echo "$XDG_STATE_HOME"
echo "$SSH_AUTH_SOCK"

# repo scripts (0.2.7 qD)
bash ./tools/linux-env-diagnostics.sh
bash ./tools/linux-smoke.sh
```

## macOS (compile/layout-verified checklist, no hard gate unless runner exists)

| Tool / package | Status | Purpose / notes |
|---|---|---|
| Xcode Command Line Tools | required | Compiler/linker/toolchain baseline. |
| .NET SDK 10.0.x | required | Build/tests/publish. |
| PowerShell 7 (`pwsh`) | recommended | Run `tools/dev.ps1` parity commands. |
| Git | required | Checkout/build. |
| OpenSSH client/server (`ssh`, `sshd`) | required for rig smoke | Localhost SSH/agent checks when a macOS rig is available. |
| `fontconfig` (`brew install fontconfig`) | optional | Font fallback diagnostics (AppKit/CoreText is primary runtime path). |

Checklist:
- `dotnet build CsSshClient.slnx -c Debug` clean.
- `dotnet test ...` for Core/Ssh/Desktop on macOS runner/rig (record preconditions/skips).
- `dotnet publish src/CsSshClient.Desktop/CsSshClient.Desktop.csproj -c Release -r osx-arm64 --self-contained false` (or `osx-x64`) succeeds.
- Run `--version/--help` smoke for published app; verify no unexpected native dependency errors.
- Manual GUI checks (when available): font fallback, clipboard, window chrome, SSH localhost connect/cancel.

## Safety / hygiene
- Do not install tools that capture secrets into shared logs; keep diagnostic captures sanitized.
- For native crash dumps (`createdump`/core/procdump), treat outputs as sensitive (may contain memory secrets); keep opt-in and store under configured dump dir.
- Prefer opt-in rig smoke scripts (`tools/dev.ps1`) over always-on CI gates for live/WSL/packaging probes.
