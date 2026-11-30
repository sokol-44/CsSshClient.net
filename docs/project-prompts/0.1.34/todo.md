# Task Log: 0.1.34 — Port Forwarding, Proxy & ProxyJump

Spec: `docs/project-prompts/0.1.34-add-forwarding-and-proxy.md`
Plan: `docs/project-prompts/0.1.34/plan.md`

## T1 — forward-spec parser + CLI [x]
- [x] Core `ForwardSpec`/`ForwardKind`/`ForwardSpecParser`: `[bind:]port:host:hostport` (`-L`/`-R`), `[bind:]port` (`-D`); listen port 0 = OS-assigned, destination 1-65535, reject ambiguous binds/IPv6 brackets, host required for local/remote
- [x] CLI accept `-L`/`-R`/`-D`/`-g`; removed `-g`/`-L`/`-R` fail-fast entries in `docs/todo/todo-command-line.md`; `-o ExitOnForwardFailure=yes|no`
- [x] `CommandLineOptions`/`SessionProfile`: `LocalForwards`, `RemoteForwards`, `DynamicForwards`, `GatewayPorts`, `ExitOnForwardFailure` (non-secret; JSON round-trip test extended)
- [x] Desktop VM wiring (`MainWindowViewModel` → `QuickConnectViewModel` → profile)
- [x] Tests: new `ForwardSpecParserTests` (11 cases incl. happy/unhappy/pairs), updated unsupported-switch + usage matrices; version bump 0.1.33→0.1.34
- Verification: build 0 warnings / 0 errors; tests 689/689 green (Core 117, Ssh 116, Terminal 373, Desktop 83)

## T2 — forwarding execution [x]
- [x] `ForwardingManager` maps specs → `ForwardedPortLocal`/`ForwardedPortRemote`/`ForwardedPortDynamic` via injectable `IForwardedPortFactory`; attach (`AddForwardedPort`) then `Start()`
- [x] Bind address: loopback default, `-g` → `0.0.0.0`; remote uses IPAddress overload; `BoundPort` read back after start (port 0 = OS-assigned)
- [x] Teardown: `SshNetSession.DisposeCoreAsync` stops ports first, then cancels read loop / disposes client; no I/O under terminal lock
- [x] `Closing`/`Exception`/`RequestReceived` subscribed in `SshForwardedPortHandle`; diagnostics level 1/2, secret-free
- [x] `ExitOnForwardFailure=yes` rolls back started forwards and rethrows; otherwise refused forwards are logged and skipped
- [x] Offline tests: `ForwardingTests` (6 cases) — factory mapping, gateway bind, start/stop order, rollback, skip, idempotent swallow
- Verification: build 0 warnings / 0 errors; tests 695/695 green (Core 117, Ssh 122, Terminal 373, Desktop 83). One unrelated pre-existing Terminal flake observed once (`InputHandler` static-dictionary race under parallel tests); clean on re-run. Live shutdown proof deferred to T5 rig scenarios (manual-only).

## T3 — proxy [ ]
- [ ] CLI `-o Proxy=None|Socks4|Socks5|Http`, `-o ProxyHost=`, `-o ProxyPort=`, `-o ProxyUser=` (+ runtime masked password, never persisted)
- [ ] `CommandLineOptions`/`SessionProfile` proxy fields (no password field); proxy-aware `ConnectionInfo` built from existing auth methods
- [ ] Invalid proxy type/host/port → exit 2 before TCP; tests incl. secret audit (password absent from sessions.json + diagnostics)
- Verification: build 0 warnings; tests green; secret audit clean

## T4 — ProxyJump [ ]
- [ ] Reuse `-o ProxyJump=` parse; compose jump chain via jump-hop `ForwardedPortLocal` + target `ConnectionInfo`
- [ ] Cap hop count (default 3), reject loops; destination user config not applied to jump hosts
- [ ] Offline tests; rig validation if available, else doc limitation + gap register
- Verification: build 0 warnings; tests green; no untestable shipped path

## T5 — tests/docs/commits [ ]
- [ ] RigProbe scenarios: local/remote/dynamic round-trip, gateway bind, SOCKS5/HTTP proxy, jump hop (scenarios authored; execution manual-only)
- [ ] Fuzz seeds + `tools/fuzz.dict` tokens for new CLI/JSON surface
- [ ] Docs: `docs/usage.md`, `docs/changelog.md`, `AGENTS.md` Current State, `docs/todo/todo-command-line.md`; gap registers for Non-goals
- [ ] Final build 0 warnings / tests green; conformance 76/76; fuzz 5/5 unchanged; `git diff --check` clean; one commit per task
- Verification: spec §5 acceptance criteria met
