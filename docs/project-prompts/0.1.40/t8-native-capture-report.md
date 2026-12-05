# 0.1.40 T8 - native crash capture helper: manual verification

Host: Windows, procdump 12.02 at
`C:\Program Files (x86)\Tool\SysInternals\procdump64.exe`, configured only in
the gitignored `tools/tools-config.local.json`:

```json
{ "version": 1, "tools": { "procdump": { "path": "C:\\Program Files (x86)\\Tool\\SysInternals\\procdump64.exe" } } }
```

## Commands

Dry run (resolution + exact command, nothing launched):

```powershell
pwsh -NoProfile -File tools/dev.ps1 dump-capture -DryRun
```

Real capture (default `-AppArgs --foreground --test-crash=bg`, `-DumpCount 1`,
`-DumpDir tools/.dumps`):

```powershell
pwsh -NoProfile -File tools/dev.ps1 dump-capture
```

Effective procdump invocation:

```text
"C:\Program Files (x86)\Tool\SysInternals\procdump64.exe" -accepteula -ma -e -n 1 \
  -x C:\cygwin64\home\msokolowski\git\CsSshClient.net\tools\.dumps \
  C:\cygwin64\home\msokolowski\git\CsSshClient.net\src\CsSshClient.Desktop\bin\Debug\net10.0\CsSshClient.Desktop.exe \
  --foreground --test-crash=bg
```

## Result (2026-12-05 11:16:56 local)

- procdump attached, captured the unhandled background-thread exception and
  wrote the dump; it then exited with code 1 (its normal "target crashed"
  outcome; the dump file is the evidence).
- Dump: `tools/.dumps/CsSshClient.Desktop.exe_261205_111656.dmp`, 265.3 MB
  (`-ma` = full memory).
- The same run also produced the managed artifacts: a synchronous
  `tools/.dumps/dump-*.txt` and a `session-*.log` line sequence ending in
  `crash: reason=crash`.
- Dumps stay gitignored (`tools/.dumps/`); this is a recorded manual run, not a
  `dotnet test` gate.

## Absence path

With `tools-config.local.json` moved away and no `CSSH_PROCDUMP_PATH`,
`dump-capture -DryRun` printed the five resolution sources and the two recipes
(procdump download URL + the three WER `LocalDumps` `reg add` commands for the
per-image `CsSshClient.Desktop.exe` key). Nothing was installed or changed.

## Script checks

- `pwsh -NoProfile -File tools/dev.ps1 lint` -> `PASS lint scope=tools findings=0`.
- `-ApplyWer -RemoveWer` -> `ERROR ... conflicts with ...`, exit 2.
- `dev.ps1 dump-capture help -NoRender` renders the section from
  `docs/development/dev-commands.md`.
