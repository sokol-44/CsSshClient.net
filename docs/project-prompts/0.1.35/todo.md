# Task Log: 0.1.35 — SFTP Panel & SCP Transfer

Spec: `docs/project-prompts/0.1.35-add-sftp-scp.md`
Plan: `docs/project-prompts/0.1.35/plan.md`

## T1 — transfer contract + Ssh service [x]
- [x] Core `RemoteFileEntry`, `IFileTransferService`, `IFileTransferSessionFactory`; `SessionProfile.TransferTimeoutSeconds`/`TransferBufferSize` (non-secret, finite defaults 30 s / 32768 B)
- [x] Ssh `FileTransferService` over injectable `IFileTransferClientFactory`; independent SFTP/SCP clients from the live `ConnectionInfo`; TOFU via extracted `HostKeyDecisionHelper.Apply` (shared by shell/hops/transfers)
- [x] Gate + lifetime CTS + finite timeout; progress callbacks; cancellation; dispose-before-disconnect; diagnostics secret-free. SSH.NET API verified by reflection on 2026.0.1 DLL; `ScpClient(ConnectionInfo)` is OBSOLETE (path injection) → used `RemotePathTransformation.ShellQuote`
- [x] `SshNetSession : IFileTransferSessionFactory`, `SessionBundle.FileTransfer` (optional, fake-safe)
- [x] Tests: `FileTransferServiceTests` (8 offline cases), `FileTransferContractTests` (5 cases incl. legacy JSON + secret audit); version bump 0.1.34→0.1.35
- Verification: build 0 warnings / 0 errors; tests 748/748 green (Core 147, Ssh 144, Terminal 373, Desktop 84)

## T2 — SFTP panel [x]
- [x] Desktop `FileTransferViewModel`: list/upload/download/create dir/delete (file+dir), cancel, status/progress, UI-thread marshalling
- [x] `TerminalView` bottom panel + status-bar toggle; `TerminalViewModel` owns/disposes the VM + per-session service on disconnect/reconnect/tab close (mid-transfer cancel)
- [x] Tests: `FileTransferViewModelTests` (7 AvaloniaFact cases: listing/selection, upload path+bytes, download bytes, delete kind, mkdir, no-service degradation, cancel)
- Verification: build 0 warnings / 0 errors; tests 755/755 green (Core 147, Ssh 144, Terminal 373, Desktop 91). Avalonia 12 `TextBox.Watermark` is obsolete → `PlaceholderText`.

## T3 — SCP transfer [x]
- [x] `ScpUploadAsync`/`ScpDownloadAsync` on the service (stream-wrapped over the reflection-verified `Upload(Stream,path)` / `Download(path,Stream)`; `Uploading`/`Downloading` events → `IProgress<ulong>`; finite profile timeout; `RemotePathTransformation.ShellQuote` blocks path injection)
- [x] Panel actions (`SCP Upload`/`SCP Download`) + 2 dedicated VM tests; no CLI switch (`-s` remains fail-fast, note recorded for `docs/todo/todo-command-line.md`)
- Verification: build 0 warnings / 0 errors; tests 757/757 green (Core 147, Ssh 144, Terminal 373, Desktop 93)

## T4 — tests/docs/commits [x]
- [x] RigProbe scenarios authored: `sftp-put-get`, `sftp-list-delete`, `scp-put-get` (4 MB md5-verified payloads, remote cleanup); registered in `Program.cs` + `tools/dev-lib/rig.ps1` catalog. RigProbe builds 0 warnings. Execution manual-only (never a gate).
- [x] Fuzz: `tools/fuzz.dict` JSON tokens `transferTimeoutSeconds`/`transferBufferSize` (no new CLI surface)
- [x] Docs: `docs/usage.md` (v0.1.35 + transfer-panel section), `docs/changelog.md`, `AGENTS.md` Current State, `docs/todo/todo-command-line.md` (`-s` note), `docs/todo/todo-sshnet-only.md` (obsolete SCP ctor finding)
- [x] Final build 0 warnings / 0 errors; tests 757/757 green; conformance 76/76; fuzz 5/5 NO FINDINGS (10 s/target); `git diff --check` clean; one commit per task
- [x] Local memory `.serena/memories/0-1-35-sftp-scp.md` written
- Verification: spec §5 acceptance criteria met except live rig round-trips (manual-only by design)
