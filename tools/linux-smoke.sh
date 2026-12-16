#!/usr/bin/env bash
set -euo pipefail

# 0.2.7 qD: opt-in Linux smoke checks. No secrets. Run from CsSshClient.net repo root.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

echo "== Linux smoke =="
bash ./tools/linux-env-diagnostics.sh

echo "== dotnet build =="
dotnet build CsSshClient.slnx -c Debug

echo "== targeted tests (no live-agent/GUI preconditions required) =="
dotnet test tests/CsSshClient.Ssh.Tests/CsSshClient.Ssh.Tests.csproj -c Debug --filter "FullyQualifiedName~AgentProtocolTests|FullyQualifiedName~CancelMidHandshake|FullyQualifiedName~FailedAuth_ErrorsNeverContainSecrets"

echo "== publish (optional manual step) =="
echo "Run: dotnet publish src/CsSshClient.Desktop/CsSshClient.Desktop.csproj -c Release -r linux-x64 --self-contained false -o ./artifacts/linux-smoke"
echo "Then: ldd ./artifacts/linux-smoke/libSkiaSharp.so | head"
echo "Then: ./artifacts/linux-smoke/CsSshClient --version || ./artifacts/linux-smoke/CsSshClient --help"
echo "== end =="
