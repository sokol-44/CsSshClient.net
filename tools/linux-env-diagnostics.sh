#!/usr/bin/env bash
set -euo pipefail

# 0.2.7 qD: opt-in Linux env diagnostics for local/rigger runs. No secrets.
echo "== CsSshClient Linux env diagnostics =="
date -u +"utc=%Y-%m-%dT%H:%M:%SZ" || true
echo "kernel=$(uname -a 2>/dev/null || true)"
echo "dotnet=$(dotnet --version 2>/dev/null || echo missing)"
echo "locale=$(locale 2>/dev/null | tr '\n' ' ' || true)"
echo "DISPLAY=${DISPLAY:-}"
echo "WAYLAND_DISPLAY=${WAYLAND_DISPLAY:-}"
echo "DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:+set}" # value redacted
echo "SSH_AUTH_SOCK=${SSH_AUTH_SOCK:+set}" # value redacted
echo "XDG_CONFIG_HOME=${XDG_CONFIG_HOME:-}"
echo "XDG_DATA_HOME=${XDG_DATA_HOME:-}"
echo "XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-}"
if command -v fc-match >/dev/null 2>&1; then
  echo "fc-match-monospace=$(fc-match -f '%{family} | %{file}\n' monospace | head -n 1)"
else
  echo "fc-match=missing"
fi
if command -v ldd >/dev/null 2>&1; then
  echo "ldd=present"
else
  echo "ldd=missing"
fi
if command -v strace >/dev/null 2>&1; then echo "strace=$(strace -V 2>&1 | head -n 1)"; else echo "strace=missing"; fi
if command -v script >/dev/null 2>&1; then echo "script=present"; else echo "script=missing"; fi
if command -v gdb >/dev/null 2>&1; then echo "gdb=$(gdb --version 2>/dev/null | head -n 1)"; else echo "gdb=missing"; fi
echo "== end =="
