# 0.1.3 Task List — Command-Line Parameters

Plan: `plan.md` (this dir). Source spec: `docs/project-prompts/0.1.3-add-command-line.md`.
Gates per task: `dotnet build LightSshClient.slnx -c Debug` then
`dotnet test LightSshClient.slnx --no-build` (0 warnings, all green).
Commit per task: `Milestone 0.1.3 - T<N> <summary>`.

## T1: Core CLI parser

**Description:** `Core/CommandLine/CommandLineOptions.cs` (immutable record)
+ `CommandLineParser.TryParse(string[], out options, out string? error)`.
Switches: `-l -p -i -c -o -v/-vv/-vvv -V`, positional `[user@]host`, `--`
end-of-switches. `-o` whitelist: HostName, Port, User, Cipher/Ciphers,
Compression=none, StrictHostKeyChecking=ask|accept-new (yes→accept-new note;
no→error). Unsupported-but-recognized spec switches (-A -b -f -g -L -N -R
-s -T -t) → error naming docs/todo/todo-command-line.md. Unknown switch → error.
Args after host → error (no exec). Precedence: explicit flags > -o > defaults;
later -o wins. Port range 1–65535 validated. Every happy path paired with
unhappy tests (spec item 1).

**Acceptance criteria:**
- [x] All implemented switches parse; user@host split; `--` honored
- [x] Every happy path has ≥1 unhappy pair (missing value, bad port, unknown switch, unsupported switch, trailing args, bad -o)
- [x] ≥20 tests; BCL-only (no new packages)

**Findings (2026-11-23):** `CommandLineParserTests` (46 incl. theories).
SessionProfile.Ciphers added here (T1 compile dependency). Record equality
compares IReadOnlyList by REFERENCE — JsonSessionStorageTests round-trip now
compares the cipher sequence separately. Core 69/69.

**Dependencies:** none. **Files:** `Core/CommandLine/*`,
`tests/LightSshClient.Core.Tests/CommandLineParserTests.cs`. **Scope:** M.

## T2: Cipher restriction

**Description:** `SessionProfile.Ciphers` (IReadOnlyList<string>, default
empty = SSH.NET order). `SshNetSession.BuildConnectionInfo` reorders
`ConnectionInfo.Encryptions` to the given order; names validated against the
supported dictionary (unknown → ArgumentException before TCP). Parser `-c`
/ `-o Ciphers=` feed it. Persisted as non-secret metadata.

**Acceptance criteria:**
- [x] Restricted order applied; unknown cipher rejected pre-connect
- [x] Round-trips through JsonSessionStorage; old sessions.json still loads
- [x] ≥5 tests incl. unhappy (unknown name, empty list element)

**Findings (2026-11-23):** `CipherPreferenceTests` (7). SSH.NET 2026.0.1
`ConnectionInfo.Encryptions` is `IOrderedDictionary<string, CipherInfo>`
(NOT Func&lt;Cipher&gt; — older API). Validate-then-Clear-then-reinsert keeps
rejected lists from partial mutation. Ssh 66/66.

**Dependencies:** T1. **Files:** `Core/Models/SessionProfile.cs`,
`Ssh/SshNetSession.cs`, tests. **Scope:** S.

## T3: Desktop bootstrap + auto-connect

**Description:** `Program.Main`: parse args → `-V` print version exit 0;
error → usage stderr exit 2; `-v` → SshDiagnostics.Enable (CLI overrides
LIGHTSSH_DEBUG). Valid options → `App.StartupOptions`; MainWindowViewModel
opens a pre-filled QuickConnect tab and auto-connects when Host+Username
present (reuses ConnectRequested swap). No args → unchanged behavior.

**Acceptance criteria:**
- [x] -V prints version, exit 0, no window; parse error exit 2 + usage
- [x] Startup options pre-fill and auto-connect; missing user → form only
- [x] ≥6 headless tests; existing Desktop tests green

**Findings (2026-11-23):** `CliStartupTests` (8). Avalonia classic lifetime
re-parses args → bootstrap with `[]` (CLI fully handled in Main).
`App.StartupOptions` static → `MainWindowViewModel.ApplyStartupOptions`
reuses QuickConnect ConnectCommand path. Transport connect failure lands in
TerminalViewModel.DisconnectReason banner (swap happens on validation, not
connect success). WinExe exit codes invisible to pwsh direct invocation —
verify via `Start-Process -PassThru -Wait`. Desktop 54/54.

**Dependencies:** T1, T2. **Files:** `Desktop/Program.cs`, `App.axaml.cs`,
`ViewModels/MainWindowViewModel.cs`, tests. **Scope:** M.

## Checkpoint A
- [x] Build 0 warnings; all tests green
- [x] Smoke: `-V` output; `-L 1:2:3` exit 2; `-p abc` exit 2

## T4: Rig scenario + gap register

**Description:** RigProbe `cli-options`: parse a realistic argv
(`-l testbash -p 22 -c aes128-ctr -o Compression=none host`), build profile,
connect live, echo marker, assert negotiated cipher is the restricted one
(via debug sink), disconnect. Write `docs/todo/todo-command-line.md` covering
every unimplemented spec switch with reason + deferred version.

**Acceptance criteria:**
- [x] cli-options PASS live; full rig suite green
- [x] Gap register covers all 10 unsupported switches + exec/positional-command

**Findings (2026-11-23):** cli-options asserts BOTH our "cipher preference"
line and SSH.NET's "Creating aes128-ctr server/client cipher" — proves
negotiation honored the restriction live. Rig 33/33. Spec testing items 2–7
already covered by 0.1.1 (rig suite re-run as regression here).

**Dependencies:** T2, T3. **Files:** `tools/RigProbe/Program.cs`,
`docs/todo/todo-command-line.md`. **Scope:** S.

## T5: Release wrap-up

**Description:** Version 0.1.3; README/AGENTS/usage (CLI reference)/docs
index; Serena memories; Release build+tests; rig suite; commit; tag v0.1.3.

**Acceptance criteria:**
- [x] Debug + Release 0 warnings; all tests green both configs; rig green
- [x] Docs/memories current; tag created

**Findings (2026-11-23):** Suite 394/394 Debug+Release (69 Core + 66 Ssh +
205 Terminal + 54 Desktop); rig 33/33. README/AGENTS/usage (CLI reference) +
docs index + Serena memories updated. -V prints 0.1.3.0 after version bump.

**Dependencies:** all. **Scope:** S.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
