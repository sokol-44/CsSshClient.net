# 0.1.19 Capture report - host evidence

Target: RigProbe (PID 28384) driven through all scenarios against rig 192.168.0.12:22; same TerminalBridge/XtermEngine feed path as the Desktop app, headless. Date: 2026-11-24. Artifacts: `tools/.profile/20261124-193021-all-LightSshClient/` (gitignored). Script: `tools/profile.ps1`.

## Commands (exact)
- `dotnet build tools/RigProbe/RigProbe.csproj -c Release`; `Start-Process tools/RigProbe/bin/Release/net10.0/RigProbe.exe` -> PID 28384.
- `pwsh -NoProfile -File tools/profile.ps1 -Mode trace -ProcessId 28384 -Seconds 12` -> separate trace-only run `tools/.profile/20261124-192959-trace-LightSshClient/`.
- `pwsh -NoProfile -File tools/profile.ps1 -Mode all -ProcessId 28384 -Seconds 12 -SkipPerfViewDownload` -> main run.
- `dotnet-trace report <run>/trace.nettrace topN -n 12`
- `dotnet-gcdump report <run>/heap.gcdump`
- `dotnet-dump analyze <run>/process.dmp -c "clrthreads"`
- PerfView 4.0.2 (`tools/.profile/perfview/PerfView.exe`): `PerfView.exe /NoGui UserCommand GCStats <run>/trace.nettrace` -> `<run>/trace.gcStats.html`, `trace.gcStats.28384.csv`. Syntax verified from `CommandLineArgs.cs`: `NoDashOnParameterSets=true`, `ParameterSetsWhereQualifiersMustBeFirst={"run","UserCommand"}` -> qualifier `/NoGui` first, then `UserCommand GCStats <file>` (no slash on command token).
- Optional HTML -> Markdown for docs: `pandoc -f html -t markdown --extract-media=media <run>/trace.gcStats.html -o <run>/trace.gcStats.md` (pandoc 3.14 installed by user, DeepWiki `jgm/pandoc`; syntax verified via DeepWiki).
- SpeedScope 1.25.0: `speedscope <run>/trace.speedscope.json` (opens local browser). Screenshot: `speedscope-flame.png` in this dir.
- PerfView GUI default `View` verified: window title `PerfView C:\...\tools\.profile\20261124-193021-all-LightSshClient` after opening the trace. CPU stacks also available as text via `dotnet-trace report ... topN`.

## Artifacts (SHA256)
| File | Bytes | SHA256 |
|---|---|---|
| commands.log | 6368 | A144ED3811C09E9929B333ADB9F6A66904ED7D72EB552C7F9933B1FBEA5D197F |
| counters.csv | 2696 | 9537F5C066CAA6129617F94038522FBF8C31193192F7D21A94333FB1B2BE2A27 |
| heap.gcdump | 555949 | DFAD02A7FA993BA130AAA60BA305AD0E57AE204FA8F8E4FB0C2C8B0BC53F8D89 |
| process.dmp | 143268033 | 8C7809E0E52B37D8496CE77AF35CA484EC0A2B5B57A785C838105A6B7E9F4A92 |
| trace.gcStats.28384.csv | 739 | 1FC76E664FB4D7FA82209603ACA88E0B9F106F7317CEC259DF0C3B782522A46A |
| trace.gcStats.html | 16041 | F7B9B25AC4CC7EF4DD29BC110624890C2E5A9F13AA18A574FA6B28281047EF48 |
| trace.nettrace | 4256850 | 2402785A9BE25FA1634BB14D3E02F11BD09DF574120AE6FCB820C2BFAD78CA05 |
| trace.nettrace.etlx | 9431709 | 8AF7598F8AB2F54ED61073B86B5DB8F74C0E61C711B9E58B005FE8B2A406E10D |
| trace.speedscope.json | 133665 | F56B459F34B6347EEDB25552568213A133035FC2968132BC6C9BB2283D5B553A |

## Readability proof (output excerpts)
- `dotnet-trace report topN`: 1. LowLevelLifoSemaphore.WaitForSignal 33.98%; 2. WaitHandle.WaitOneNoCheck 21.81%; 3. ShellStream.Read 10.97%; 4. Monitor.Wait 10.97%; 6. Session.ReceiveMessage 10.97%; 11. ThreadPool.WorkerThreadStart inclusive 45.13%.
- `dotnet-gcdump report`: 1,508,041 GC heap bytes / 14,172 objects; top: `System.Int32[]` 49,200 B, `XtermSharp.BufferLine[]` 40,216 B, `System.String` 36,688 B, `System.Byte[]` 16,408 B (6 objects >10 KB).
- `dotnet-dump analyze clrthreads`: ThreadCount 15, BackgroundThread 12, DeadThread 2; all live threads in Preemptive GC mode; no `_terminalLock` hold observed at capture instant (see analysis.md).
- PerfView GCStats CSV: 3 Gen0 GCs, pause 0.653/0.291/0.607 ms, alloc 0.52/0.50 MB/s, peak 18.35 MB, after 16.83 MB.
- `dotnet-counters collect` CSV: `GC Heap Size (MB)` 13.62 MB at start, Gen0/1/2 counts and alloc-rate series captured.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
