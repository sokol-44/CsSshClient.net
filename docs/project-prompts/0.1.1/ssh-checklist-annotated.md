# SSH Client Test Checklist — Annotated (0.1.1 T16)

Source: `docs/ssh_client_test_checklist.md`. Every item annotated:
**covered** (existing test/scenario), **added** (this milestone), or
**N/A** (architecture scope rule cited). Suite at annotation: 296 unit tests,
30 rig scenarios.

## 1. Host Key Verification & MITM Protection

- [x] **Unknown host key** — covered: `KnownHostsVerifierTests.UnknownHost_AcceptAndSave_PromptsAndPersists`, `UnknownHost_NoCallback_FailsClosed`; rig `tofu-first-use-persist`.
- [x] **Known host key match** — covered: `KnownMatchingHost_TrustsSilently_WithoutPrompt`.
- [x] **Host key changed / rotated** — covered: `MismatchedHostKey_Reject_AbortsAndWarns`, `MismatchedKey_NoCallback_FailsClosed_NoOverwrite`, `MismatchedHostKey_AcceptAndSave_UpsertsFingerprint`; rig `tofu-mismatch-reject`.
- [x] **Non-standard port lookup** — covered: `HostLookup_IsCaseInsensitive_AndPortScoped`; added: `SshChecklistGapTests.KnownHosts_NonStandardPort_PersistedAndScoped` (persistence + coexistence).
- [x] **IP / DNS / ProxyJump resolution** — partial/N/A: host+port keying is string-based (IP and DNS aliases are distinct entries — same as OpenSSH without `CheckHostIP`); ProxyJump is N/A (architecture: no bastion/jump support in 0.1.x, `00-architecture-and-boundaries.md` scope).
- [x] **Weak algorithm rejection** — added (policy pin): `SshChecklistGapTests.WeakHostKeyAlgorithms_Sha1RsaIsLastResort`. SSH.NET prefers ed25519/ecdsa/rsa-sha2; SHA-1 ssh-rsa kept last-resort (documented, not removed in a PATCH — see `sshnet-verification.md`).

## 2. Authentication Edge Cases

- [x] **Passphrase-protected keys** — covered: `OpenSshKeyLoadingTests` (6), `KeyFileUnhappyPathTests` (10: wrong/empty/cancelled/truncated, retry bounds); rig `wrong-passphrase-retry`, `key-auth-ed25519`, `key-auth-ppk-v3`.
- [ ] **SSH Agent integration** — N/A 0.1.x; scheduled 0.1.4 (`docs/project-prompts/0.1.4-add-agents.md`).
- [ ] **Multiple keys & IdentitiesOnly** — N/A: one `PrivateKeyPath` per profile (Core model, `01-core-contracts.md`); no key-directory scanning by design.
- [x] **keyboard-interactive vs password** — covered: `AuthenticationPromptBridgeTests` (5: secret masking, echo, order, cancel, fail-closed), `PromptPasswordAuthenticationMethod` lazy prompt; rig `password-auth`. Server-side keyboard-interactive not offered by rig sshd (known gap, server config).
- [ ] **Certificates & hardware keys** — N/A: not targeted in 0.1.x (architecture scope: OpenSSH/.ppk key files only).

## 3. Connection Lifecycle, Timeouts & Keepalives

- [x] **TCP connect timeout** — added: rig `connect-timeout` (silent listener, `SshOperationTimeoutException` ~10 s); `PuttyTransportRegressionTests.Putty083_SilentServer_TimesOutBounded`.
- [x] **Handshake & auth timeouts** — added: `Putty079_ServerClosesAfterIdent_FailsFastCleanDispose`, `SshChecklistGapTests.CancelMidHandshake_AbortsCleanly`; `ConnectionInfo.Timeout=10s` covers banner/KEX stalls.
- [ ] **Keepalive probes** — partial: `KeepAliveInterval=15s` configured (`SshNetSession`); dead-peer detection after missed thresholds is SSH.NET-internal, not fault-injected (rig NAT-drop simulation deferred; covered-by-dependency).
- [x] **Graceful disconnect** — added: `SshChecklistGapTests.GracefulDisconnect_SingleEvent_IdempotentDispose` (exactly-once event, idempotent dispose); `DisposeCoreAsync` order (cancel→dispose stream→await loop→client.Disconnect→dispose) sends SSH_MSG_DISCONNECT via SSH.NET; rig scenarios dispose 30 sessions cleanly.
- [x] **Error/cancellation cleanup** — added: `CancelMidHandshake_AbortsCleanly`; covered: `KeyFileUnhappyPathTests` failed-connect dispose paths.
- [ ] **Reconnection backoff** — N/A: no auto-reconnect implemented (user-driven reconnect only, `04-avalonia-ui-and-mvvm.md`).

## 4. Transport Layer, KEX & Ciphers

- [x] **Banner exchange quirks** — added: `Putty076_PreAuthGarbageFlood_FailsFastBounded` (8 MB garbage; SSH.NET 2026.0.0 caps version-exchange data, GHSA-h5q6-2gr6-3g3m). Slow/`\n`-only banners: SSH.NET-internal, covered-by-dependency.
- [ ] **Algorithm negotiation mismatch** — covered-by-dependency: SSH.NET throws `SshConnectionException` with the failed negotiation; no client code path to test beyond the wrapper (documented `sshnet-verification.md`).
- [x] **Mid-session rekeying** — covered-by-dependency + rig: `big-transfer` (4 MB down + 256 KB up crosses rekey thresholds on OpenSSH 10 defaults); SSH.NET 2026.0.1 #1823 fixed SendMessage/rekey race.
- [x] **Packet framing & partial reads** — covered: `TerminalBridgeTests.Feed_LargePacket_SlicedMidSequence_ParsesCorrectly`, `Feed_SplitUtf8AcrossPackets_Decodes` (terminal layer); SSH framing is SSH.NET-internal.

## 5. Channels, PTY, Signals & I/O Handling

- [x] **Window size / flow control** — added: rig `big-transfer` (both directions >window-size, md5-verified; rekey substitute approved).
- [ ] **Out-of-order stdout/stderr/exit-status** — N/A: shell-stream only (no exec channels in 0.1.x; `02-ssh-and-ppk-spec.md`).
- [x] **PTY allocation & SIGWINCH** — covered: rig `sigwinch-resize`, `tmux-resize`; `TerminalBridgeTests.Resize_NotifiesRemote_OncePerChange`; TERM=xterm-256color pinned in `SshNetSession`.
- [ ] **Local terminal raw mode restoration** — N/A: GUI app, no local termios (Windows/Avalonia; architecture).
- [ ] **Line-ending preservation (non-PTY exec)** — N/A: no exec channels; PTY EOL owned by remote (`ConvertEol=false`).

## 6. Port Forwarding, Subsystems & SFTP

- [ ] **Local/Remote/Dynamic forwarding** — N/A: explicitly out of scope (`architecture.md`: no mRemoteNG-class features; 0.1.x shell-only).
- [ ] **Subsystems (sftp)** — N/A: same scope rule.

## 7. Concurrency, Security & Error Hygiene

- [x] **Concurrent channel writes** — covered: `SshNetSession._writeLock` serializes UI input + terminal auto-responses; `TerminalBridgeTests.DeviceStatusReport_RoutesToSession` exercises the race path; rig flood scenarios stress it live.
- [x] **Memory & DoS limits** — added: `SshChecklistGapTests.OversizedAuthPrompt_TruncatedForUi_AnswerIntact` (1 MB prompt → 4 KB UI bound, vendor edit `AuthenticationPromptBridge.MaxPromptLength`); covered: `ParserRobustnessTests` (oversized CSI/OSC/REP), `HugeOscTitle_Bounded`; SSH.NET packet-size caps covered-by-dependency.
- [x] **Log & error sanitization** — added: `SshChecklistGapTests.FailedAuth_ErrorsNeverContainSecrets`; covered: `KeyFileUnhappyPathTests.FailureMessages_DoNotLeakPassphrase`.
