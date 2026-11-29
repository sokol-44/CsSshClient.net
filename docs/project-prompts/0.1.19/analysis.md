# 0.1.19 Analysis - evidence, not guesswork

Source captures: `capture-report.md` (2026-11-24, RigProbe PID 28384, 39/39 scenarios PASS). 0.1.13 baseline numbers were deferred in that increment (`docs/prompt/0.1.13/prompt.md`); this is the first measured baseline, so "regression vs 0.1.13" cannot be computed. Contract compared instead: Milestone 5 ≤4 ms parse / ≤30 ms lock wait.

## Tool paths proven on this host
- `dotnet-trace collect` (SampleProfiler + GC keyword) -> `trace.nettrace` + `trace.speedscope.json`; `dotnet-trace report topN` readable.
- `dotnet-counters collect` -> `counters.csv` (alloc rate, GC heap, GC counts).
- `dotnet-gcdump collect` -> `heap.gcdump`; `dotnet-gcdump report` readable.
- `dotnet-dump collect` -> `process.dmp`; `dotnet-dump analyze -c clrthreads` readable (dump pauses target; local only).
- PerfView 4.0.2 `PerfView.exe /NoGui UserCommand GCStats <trace>` -> `trace.gcStats.html` + per-PID CSV (CPU-stack GUI `View` also opens the trace; no desktop screenshot of that view - CLI text stack evidence used instead).
- SpeedScope 1.25.0 `speedscope trace.speedscope.json` -> browser flamegraph; screenshot `speedscope-flame.png`.

## Hot stacks (cat/yes/urandom-equivalent flood via RigProbe)
- `dotnet-trace report topN`: `LowLevelLifoSemaphore.WaitForSignal` 33.98%, `WaitHandle.WaitOneNoCheck` 21.81%, `ShellStream.Read` 10.97%, `Monitor.Wait` 10.97%, `PortableThreadPool+IOCompletionPoller.Poll` 10.97%, `Session.ReceiveMessage` 10.97%; `ThreadPool.WorkerThreadStart` inclusive 45.13%.
- SpeedScope Time Order (screenshot): `RigProbe.Program.Main` -> `TaskAwaiter.GetResult` -> `Task.InternalWait`/`SpinThenBlockingWait` -> `ManualResetEventSlim.Wait` -> `Monitor.Wait`; thread 13976. Workload is I/O/await-bound, not CPU-bound; no hot parser frame in the top exclusive set.

## Heap / allocation
- `dotnet-gcdump report`: 1,508,041 bytes / 14,172 objects. Top >10 KB: `System.Int32[]` 49,200 B (1), `XtermSharp.BufferLine[]` 40,216 B (1), `System.String` 36,688 B (1), `System.Byte[]` 16,408 B (6).
- Counters: GC heap 12.54-14.43 MB, allocation rate ~822 KB-1.87 MB per 2 s, Gen0 0-1/2 s, Gen1/Gen2 0, % time in GC 0.
- PerfView GCStats: 3 Gen0 collections, 0.653/0.291/0.607 ms pauses, 0.50-0.52 MB/s allocation, peak 18.35 MB, after 16.83 MB.
- Interpretation: retained `BufferLine[]` is the engine's normal screen buffer; no per-slice byte[] accumulation or search-snapshot retention observed. Suspects from the spec (per-slice copies, retained line buffers, search snapshot) show no unbounded growth in this run.

## Lock / frame-budget contract
- `dotnet-dump analyze clrthreads`: 15 threads (12 background), all live threads Preemptive GC mode; no thread blocked on a managed monitor in `_terminalLock` at capture instant.
- Top exclusive stacks are semaphore/Monitor waits in the SSH read/await path, not terminal-parse lock waits. No evidence of >30 ms lock waits or >4 ms parse frames; sampling traces do not carry per-frame timing, so the contract is not directly measured here -> follow-up candidate F1.

## Findings (not fixed in this increment)
- F1: No instrumented per-frame parse/lock timing event exists; contract check relies on code review + sampling. Candidate follow-up 0.1.x: add opt-in Stopwatch counters to the feed loop (never enabled in gates).
- F2: PerfView 4.0.2 CLI gotcha - command tokens have no dash and qualifiers must be first (`/NoGui UserCommand GCStats <file>`); `GCStats <file>` and `/UserCommand ...` both fail. Verified from `CommandLineArgs.cs` (`NoDashOnParameterSets`, `ParameterSetsWhereQualifiersMustBeFirst`).
- F3: Global dotnet diagnostic tools are installed but not on PATH in this shell; wrappers must resolve `%USERPROFILE%\.dotnet\tools`.
- F4: PerfView GUI CPU-stack view opened but no desktop screenshot obtained (foreground focus from the agent shell is not reliable); CPU evidence taken from `dotnet-trace report topN` + SpeedScope instead.
- F5: 0.1.13 claimed baseline numbers do not exist; all numbers above are first-baseline.

No product-code or test-gate change is made by this increment; no vendor XtermSharp edits.

Terse machine-to-machine output only: facts, paths, and results; zero filler or narration.
