# OS test matrix & skip policy (0.2.7 / work item 1206)

Source: `docs/project-prompts/0.2.7/research/*` (qC-qE), 1206 Linux rig evidence.

## Tiers

| Tier | Name | When it runs | Evidence | Examples |
|---|---|---|---|---|
| 1 | Hard gate | Default local/CI for supported OS | Unit/integration tests, no external preconditions | Protocol framing, config parsing, cancel/timeout logic, deterministic rendering invariants |
| 2 | Opt-in rig/manual | Explicit command on prepared rig | Command + output summary + artifact path | Linux localhost SSH smoke, WSL probe, publish+`ldd`, SIGUSR1 dump/createdump probe, GUI smoke |
| 3 | Platform-precondition skip | Only when OS/runtime precondition is absent | xUnit skip reason with work-item/reason/expiry in allowlist | Windows named pipe busy semantics; Unix AF_UNIX socket cases; ssh-keygen missing |

## OS matrix (minimum)

| Area | Windows | Linux | macOS |
|---|---|---|---|
| Core/Ssh unit tests | Tier 1 | Tier 1 | Tier 1 when runner/rig exists |
| Desktop tests | Tier 1 (headless where supported) | Tier 1 where headless supported; GUI smoke Tier 2 | Tier 1/2 when runner exists |
| Agent transport semantics | Named pipe Tier 1/3 by OS | AF_UNIX Tier 1/3 by OS | AF_UNIX Tier 1/3 by OS |
| SSH localhost/interop | Tier 2/rig | Tier 2/rig | Tier 2/rig |
| Crash/dump diagnostics | Windows dump capture Tier 2 | SIGUSR1/createdump readiness Tier 2 | Compile/manual only until runner exists |

## Skip policy

- Prefer runtime precondition checks (`Assert.SkipWhen` / explicit precondition) over silent pass.
- Every skipped TRX result must be tracked in `tools/skip-allowlist.json` with `namePattern`, `reason`, `workItem`, `expires`.
- Audit TRX after test runs:

```powershell
pwsh -NoProfile -File tools/dev.ps1 check-skipped-tests -TrxPath <path.trx>
```

- Untracked/invalid/expired skips fail the audit.
- Do not use skips for broken product behavior; file/fix or gate with a real precondition.

## Linux rig smoke (opt-in)

```bash
bash ./tools/linux-env-diagnostics.sh
bash ./tools/linux-smoke.sh
```

Record evidence under the relevant work item (commands, pass/fail, artifact paths, no secrets).