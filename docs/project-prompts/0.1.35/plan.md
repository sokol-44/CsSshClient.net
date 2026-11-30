# Implementation Plan: SFTP Panel & SCP Transfer (SSH.NET parity part 3)

Source spec: `docs/project-prompts/0.1.35-add-sftp-scp.md`

## Overview

Third free patch increment of SSH.NET parity. Adds a minimal, flat SFTP panel
(list / upload / download / mkdir / delete) and SCP upload/download panel
actions. No new NuGet dependencies. No CLI switches (`-s`/`-f` stay fail-fast);
no change to terminal negotiation/auth defaults. Secrets are never persisted.

## Architecture Decisions

- API surface verified by reflection against `Renci.SshNet.dll` 2026.0.1
  (net10.0), not guessed: `SftpClient(ConnectionInfo)`,
  `UploadFile(Stream, string, Action<ulong>)`,
  `DownloadFile(string, Stream, Action<ulong>)`,
  `ListDirectory(string, Action<int>) -> IEnumerable<ISftpFile>`,
  `Exists/CreateDirectory/DeleteFile/DeleteDirectory`, `OperationTimeout`,
  `BufferSize`; `ScpClient(ConnectionInfo)`, `Upload(Stream, string)`,
  `Download(string, Stream)`, `Uploading`/`Downloading` events. Both derive from
  `BaseClient` (`ConnectAsync(CancellationToken)`, synchronous `Disconnect()`).
- Core stays BCL-only: `RemoteFileEntry`, `IFileTransferService`,
  `IFileTransferSessionFactory` + persisted non-secret timeout/buffer fields.
  SSH.NET types never cross into Core/Desktop.
- One `FileTransferService` per session owns independently connected
  `SftpClient`/`ScpClient` instances, built from the live terminal
  `ConnectionInfo` (same auth methods; no re-prompt). TOFU host-key decision is
  shared with the terminal via an extracted `HostKeyDecision.Apply` helper —
  every transport gets its own verification.
- Injectable `IFileTransferClientFactory` + handle interfaces mirror 0.1.34's
  `IForwardedPortFactory` seam: offline tests verify lifecycle, mapping,
  progress and cancellation without a server.
- Bounded `OperationTimeout` (profile-configurable, finite default) + cancel
  token + gate serialization; disposal cancels in-flight work and swallows
  late SSH exceptions so closing a tab mid-transfer never surfaces a
  disposed-client error. Progress is marshalled to the UI thread with
  `Dispatcher.UIThread.Post`.
- Desktop: flat `FileTransferViewModel` owned by each `TerminalViewModel` and a
  compact bottom panel in `TerminalView` — not a file browser, no drag/drop,
  wildcards, tree or remote editing (architecture scope).

## Task List

### Foundation
- [x] T1: Core transfer contract + profile settings; Ssh `FileTransferService`, client factory seam, shared TOFU helper, session factory seam
- [x] Checkpoint: build 0 warnings; tests 748/748 green (Core 147, Ssh 144, Terminal 373, Desktop 84). Reflection on 2026.0.1 found `ScpClient(ConnectionInfo)` obsolete (path injection) → `RemotePathTransformation.ShellQuote` used.

### Features
- [x] T2: Desktop SFTP panel (VM + view + tab wiring): list/upload/download/mkdir/delete, progress, cancel
- [x] T3: SCP panel actions (stream-wrapped upload/download, finite timeout, progress events)
- [x] Checkpoint: build + tests green (757/757); UI-thread progress and mid-transfer cancellation covered by tests; rig shutdown proof authored in T4 (manual-only)

### Polish
- [x] T4: RigProbe SFTP/SCP scenarios (4 MB md5-verified), fuzz JSON tokens, docs/gap registers, final verification
- [x] Checkpoint: spec §5 acceptance criteria met (rig manual-only, not a gate); one commit per task; `git diff --check` clean

## Risks and Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Sharing live `ConnectionInfo` across concurrent clients | Medium | SSH.NET clients authenticate independently; only `Current*` info fields are mutable; offline seams + rig proof |
| Transfer client accepts unverified host key | High | `HostKeyDecision.Apply` on every `HostKeyReceived`; same TOFU verifier/callback as terminal |
| UI hangs on blocking SFTP/SCP call | High | `Task.Run` + finite `OperationTimeout` + Cancel button + UI-thread progress |
| Disposed-client exception on tab close mid-transfer | High | Lifetime CTS cancels, gate serializes, late SSH exceptions swallowed by service and VM |
| Secret leak via profile JSON / diagnostics | High | No credential fields; only paths/timeouts/buffer sizes persisted; log lines contain paths/bytes only |
| Legacy `sessions.json` without new fields | Low | Record defaults deserialize cleanly |

## Open Questions

- None (user approved the spec body 2026-11-30; "For any open question do recomended action"). Unverified path-to-path overloads are deliberately avoided; stream overloads verified by reflection are used instead.
