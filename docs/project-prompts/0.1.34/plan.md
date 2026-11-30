# Implementation Plan: Port Forwarding, Proxy & ProxyJump (SSH.NET parity part 2)

Source spec: `docs/project-prompts/0.1.34-add-forwarding-and-proxy.md`

## Overview

Second free patch increment of SSH.NET parity. Adds local/remote/dynamic port
forwarding, gateway bind, SOCKS4/SOCKS5/HTTP proxy `ConnectionInfo`, and a
ProxyJump chain composed from jump-hop local forwards. Closes the 0.1.11 T3
forward-spec parser deferral and removes the `-L/-R/-D/-g` fail-fast entries.
No new NuGet dependencies; no change to existing negotiation/auth defaults
when no forwarding or proxy option is set.

## Architecture Decisions

- Core stays BCL-only: the forward-spec parser and CLI accept/validate syntax;
  the Ssh layer maps specs to `ForwardedPortLocal/Remote/Dynamic` and owns
  lifecycle (`AddForwardedPort` → `Start()`, stop-before-dispose).
- Forward specs and proxy metadata persist as non-secret `SessionProfile`
  fields (JSON). Proxy **password is never persisted**: CLI prompt / runtime
  only, held in memory for the connection.
- `-g` (gateway ports) is a bind-address policy: non-loopback bind on the
  local/dynamic listener, subject to server `GatewayPorts`. Remote bind uses
  the `ForwardedPortRemote(boundHost, boundPort, host, port)` overload.
- Port `0` ⇒ OS-assigned; read `BoundPort` back after `Start()` for local and
  dynamic ports. Remote `BoundPort` write-back is NOT assumed (unverified).
- Teardown order: stop ports → cancel read loop → dispose `ShellStream`/client
  (threading rule: no `await` while holding `System.Threading.Lock`).
- ProxyJump is a DESIGN PROPOSAL using a jump-hop `ForwardedPortLocal`; hop
  count capped (default 3), loops rejected, destination-user config is not
  applied to jump hosts. If rig validation is impossible → doc limitation +
  gap register, no shipped code path that cannot be tested offline.
- Agent forwarding, X11, ProxyCommand, GSSAPI/PKCS#11/sk-*, multiplexing,
  escape sequences and session logging remain Non-goals (dedicated specs).

## Task List

### Foundation
- [x] T1: forward-spec parser (`[bind:]port:host:hostport` / `[bind:]port`), CLI `-L/-R/-D/-g`, `ExitOnForwardFailure`, profile fields

### Checkpoint: Foundation
- [x] Build 0 warnings; parser fail-fast matrix verified; tests 689/689 green

### Features
- [x] T2: forwarding execution (SshNetSession maps specs → ForwardedPort*, lifecycle, diagnostics events)
- [x] T3: proxy CLI (`-o Proxy=`/Host/Port/User + runtime password), proxy-aware `ConnectionInfo`, secret audit
- [x] T4: ProxyJump chain composition (hop cap/loop rejection, offline tests; live rig validation recorded as pending gap)

### Checkpoint: Features
- [x] Build + tests green (736/736); offline teardown/rollback proven; proxy password absent from sessions.json and diagnostics (T3 audit)

### Polish
- [ ] T5: RigProbe scenarios, fuzz seeds/dictionary, docs/gap registers, final verification

### Checkpoint: Complete
- [ ] Spec §5 acceptance criteria met (rig manual-only, not a gate); one commit per task; `git diff --check` clean

## Risks and Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| ProxyJump composition unverified on SSH.NET | High | Offline unit tests + rig validation; if unworkable → doc limitation + gap, no unshippable path |
| Proxy password persisted/leaked to diagnostics | High | Exclude from `SessionProfile` serialization; never emit; dedicated secret-audit test |
| Port lifecycle races on disconnect | High | Stop ports → cancel read loop → dispose; no await under `System.Threading.Lock` |
| Server policy rejects non-loopback bind (`-g`) | Medium | Surface as `Exception` event at diagnostics level 1/2; document server dependency |
| Legacy `sessions.json` without new fields | Low | Record defaults (`[]`, `null`) deserialize cleanly |

## Open Questions

- None (user approved the spec body 2026-11-30; "For any open question do recomended action"). ProxyJump rig validation is conditional per spec T4.
