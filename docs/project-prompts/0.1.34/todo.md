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

## T3 — proxy [x]
- [x] CLI `-o Proxy=None|Socks4|Socks5|Http`, `-o ProxyHost=`, `-o ProxyPort=`, `-o ProxyUser=`; canonicalized to lowercase; consistency gate (enabled ⇒ host+port required; partial config rejected)
- [x] Proxy password via existing masked `PromptSecretCallback` only (NO `-o ProxyPassword` — argv rejected); held in memory for one connect
- [x] `CommandLineOptions`/`SessionProfile` proxy fields (no password field); `BuildConnectionInfo(profile, proxyPassword)` builds proxy-aware `ConnectionInfo` with the SAME auth methods
- [x] Invalid proxy values / hand-edited JSON fail before TCP; Desktop VM wiring (proxy fields + previously dropped `ProxyJump`)
- [x] Tests: `ProxyOptionTests` (CLI gate + canonicalization + secret field audit), `ProxyConnectionTests` (enum mapping, prompted password, invalid profiles, diagnostics/JSON secret audit), Desktop flow test
- Verification: build 0 warnings / 0 errors; tests 719/719 green (Core 130, Ssh 132, Terminal 373, Desktop 84)

## T4 — ProxyJump [x]
- [x] `ProxyJumpParser` (Core BCL-only): `[user@]host[:port]`, comma-separated, cap 3, loop/host-repeat rejection, IPv6 ambiguity rejected
- [x] `ProxyJumpConnector` composes real hop clients + loopback `ForwardedPortLocal` forwards; hop i carries hop i+1 (or target); final profile rewritten to last forward
- [x] Per-hop TOFU (`OnHostKeyReceived(hopProfile, ...)`) + auth; destination-only config (proxy/forwards/ProxyJump/OSC) not copied to hops
- [x] Reverse teardown on success and on mid-chain failure; `SshNetSession.DisposeCoreAsync` disposes jump connector after destination client
- [x] Offline tests: `ProxyJumpParserTests`, `ProxyJumpConnectorTests` (single/two hops, isolation, reverse teardown, invalid chain, mid-chain cleanup)
- [x] Gap register `docs/todo/todo-proxyjump.md`: live rig round-trip PENDING (rig manual-only), IPv6/cap/-J/ProxyCommand limitations documented
- Verification: build 0 warnings / 0 errors; tests 736/736 green (Core 142, Ssh 137, Terminal 373, Desktop 84)

## T5 — tests/docs/commits [x]
- [x] RigProbe scenarios authored: `forward-local`, `forward-remote`, `forward-dynamic` (SOCKS5), `forward-gateway`, `forward-exit-on-failure`, `proxy-forced-bad`, `proxyjump-two-hop`; registered in `Program.cs` + `tools/dev-lib/rig.ps1` catalog. RigProbe builds 0 warnings. Execution manual-only (never a gate).
- [x] Fuzz: `tools/fuzz.dict` CLI switch/option + JSON field tokens; byte-exact seed `tools/fuzz-seeds/cli/0.1.34-forward-proxy`
- [x] Docs: `docs/usage.md` (v0.1.34 + forwarding/proxy/ProxyJump section), `docs/changelog.md`, `AGENTS.md` Current State, `docs/todo/todo-command-line.md`, `docs/todo/todo-sshnet-only.md`; gap register `docs/todo/todo-proxyjump.md` (rig validation pending, IPv6/cap/-J/ProxyCommand limitations)
- [x] Final build 0 warnings / 0 errors; tests 736/736 green; conformance 76/76; fuzz 5/5 NO FINDINGS (10 s/target); `git diff --check` clean; one commit per task
- [x] Local memory `.serena/memories/0-1-34-forwarding-proxy.md` written
- Verification: spec §5 acceptance criteria met except live rig round-trips (manual-only by design, recorded as pending gap)
