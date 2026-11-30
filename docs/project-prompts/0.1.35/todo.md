# Task Log: 0.1.35 — SFTP Panel & SCP Transfer

Spec: `docs/project-prompts/0.1.35-add-sftp-scp.md`
Plan: `docs/project-prompts/0.1.35/plan.md`

## T1 — transfer contract + Ssh service [ ]
- [ ] Core `RemoteFileEntry`, `IFileTransferService`, `IFileTransferSessionFactory`; `SessionProfile` timeout/buffer fields (non-secret, finite defaults)
- [ ] Ssh `FileTransferService` over injectable `IFileTransferClientFactory`; independent SFTP/SCP clients from the live `ConnectionInfo`; TOFU via extracted `HostKeyDecision.Apply`
- [ ] Gate + lifetime CTS + finite timeout; progress callbacks; cancellation; dispose-before-disconnect; diagnostics secret-free
- [ ] `SshNetSession : IFileTransferSessionFactory`, `SessionBundle.FileTransfer` (optional, fake-safe)
- [ ] Tests: `FileTransferServiceTests` (offline seam), Core JSON/default tests; version bump 0.1.34→0.1.35
- Verification: build 0 warnings / 0 errors; tests green

## T2 — SFTP panel [ ]
- [ ] Desktop `FileTransferViewModel`: list/upload/download/create dir/delete (file+dir), cancel, status/progress, UI-thread marshalling
- [ ] `TerminalView` bottom panel + status-bar toggle; `TerminalViewModel` owns/disposes the VM (including mid-transfer tab close)
- [ ] Tests: VM commands with fake service + temp files; no-service degradation
- Verification: build 0 warnings / 0 errors; tests green

## T3 — SCP transfer [ ]
- [ ] `ScpUpload`/`ScpDownload` on the service (stream-wrapped, `Uploading`/`Downloading` progress events, finite timeout)
- [ ] Panel actions + tests; no CLI switch (`-s` remains fail-fast, documented note)
- Verification: build 0 warnings / 0 errors; tests green

## T4 — tests/docs/commits [ ]
- [ ] RigProbe scenarios: `sftp-put-get`, `sftp-list-delete`, `scp-put-get` (4 MB md5-verified); registered in `tools/dev-lib/rig.ps1` catalog; manual-only
- [ ] Fuzz JSON tokens for the new profile fields; docs: `usage.md`, `changelog.md`, `AGENTS.md`, `todo-command-line.md`, `todo-sshnet-only.md`
- [ ] Final build 0 warnings / tests green; conformance 76/76; fuzz 5/5 unchanged; `git diff --check` clean; one commit per task
- [ ] Local Serena memory written
- Verification: spec §5 acceptance criteria met except live rig round-trips (manual-only by design)
