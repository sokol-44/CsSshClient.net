# question-xunit-v3-test-discovery.md

Deeper research file — copy into Gemini AI for web research.

### Question

I am working in the .NET repository **CsSshClient.net** at `C:\cygwin64\home\msokolowski\git\CsSshClient.net`.
It is extracting a **vendored XtermSharp terminal-emulation engine** into a standalone MIT-licensed
library repo rooted at `src/XtermSharp.Net`. The library is headless and UI-agnostic (no Avalonia).

**Problem.** The library test project at
`src/XtermSharp.Net/tests/XtermSharp.Net.Tests/` builds cleanly (0 warnings) on both `net8.0` and
`net10.0`, but `dotnet test` reports **"No test is available"** for both TFMs, and the single
`[Theory]` test `XtermEscapeSequenceTests.EscapeSequence_MatchesXterm` fails with **"No data found
for XtermSharp.Net.Tests.Conformance.XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"**.

For comparison, the **parent** test project `tests/CsSshClient.Terminal.Tests/` (which uses the same
`xunit.v3.mtp-off 3.2.2` package) runs fine.

I need a deep research answer covering the following. Attach the concrete project facts below so the
answer does not have to guess. Attach to answer section with tips about: tools/packages that could be
installed and used to help with problem.

---

## Project facts (attach these)

### 1. Repository layout
- Parent repo root: `C:\cygwin64\home\msokolowski\git\CsSshClient.net`
- Library repo root: `src/XtermSharp.Net`
- Engine source: `src/XtermSharp.Net/src/XtermSharp.Net/` (public API: `Terminal`, `TerminalOptions`,
  `ITerminalDelegate`/`TerminalDelegate`, `ITerminalBuffer`/`IBufferLine`/`BufferCell`,
  `SearchService`, `SelectionService`; internals: `EscapeSequenceParser`, `InputHandler`, `BufferSet`,
  `CircularList<T>`).
- Test project: `src/XtermSharp.Net/tests/XtermSharp.Net.Tests/`
- Test fixtures: `src/XtermSharp.Net/tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/`
  (byte-exact xterm.js `.in`/`.text` pairs, ~76 cases) and `Fixtures/FuzzCorpus/` (5 seeds).

### 2. Engine csproj (`src/XtermSharp.Net/src/XtermSharp.Net/XtermSharp.Net.csproj`) — key lines
- `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>`
- `<RootNamespace>XtermSharp.Net</RootNamespace>`
- `<PackageId>XtermSharp.Net</PackageId>`
- `<InternalsVisibleTo Include="XtermSharp.Net.Tests" />` (so tests see internal buffer members)
- `<ProjectReference>` to nothing; references `NStack.Core` (versionless, pinned in
  `Directory.Packages.props`).
- Uses Central Package Management (all `PackageReference`s are versionless).

### 3. Library test csproj (`src/XtermSharp.Net/tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj`) — the BROKEN one
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>
    <IsPackable>false</IsPackable>
    <OutputType>Exe</OutputType>
    <GenerateDocumentationFile>false</GenerateDocumentationFile>
    <RootNamespace>XtermSharp.Net.Tests</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit.v3.mtp-off" />
    <PackageReference Include="xunit.runner.visualstudio">
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </PackageReference>
    <PackageReference Include="coverlet.collector">
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
      <PrivateAssets>all</PrivateAssets>
    </PackageReference>
  </ItemGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\XtermSharp.Net\XtermSharp.Net.csproj" />
  </ItemGroup>
  <ItemGroup>
    <None Include="Fixtures\XtermEscapeSequences\**" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
  <ItemGroup>
    <None Include="Fixtures\FuzzCorpus\**" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```
Notes: `ImplicitUsings` is **disabled** (so `System`, `System.Collections.Generic`, `System.Linq`
must be added manually — they are added in the test files). `Avalonia.Headless.XUnit` is **NOT**
referenced here (the engine has no UI).

### 4. Working parent test csproj (`tests/CsSshClient.Terminal.Tests/CsSshClient.Terminal.Tests.csproj`) — for comparison
- `<TargetFramework>net10.0</TargetFramework>` (single TFM)
- `<ImplicitUsings>enable</ImplicitUsings>` and `<Nullable>enable</Nullable>`
- `<OutputType>Exe</OutputType>`
- References **`Avalonia.Headless.XUnit 12.1.6`** and `Avalonia.Themes.Fluent 12.1.6`
- Same `Microsoft.NET.Test.Sdk 18.12.0`, `xunit.v3.mtp-off 3.2.2`, `xunit.runner.visualstudio 4.0.1`,
  `coverlet.collector 10.1.1`
- `<Using Include="Xunit" />`
- Fixture copy: `<None Include="XtermEscapeSequences\**" CopyToOutputDirectory="PreserveNewest" />`

### 5. Directory.Packages.props pins (`src/XtermSharp.Net/Directory.Packages.props`)
- `Microsoft.NET.Test.Sdk` = `18.12.0`
- `xunit.v3.mtp-off` = `3.2.2`
- `xunit.runner.visualstudio` = `4.0.1`
- `coverlet.collector` = `10.1.1`
- `Avalonia.Headless.XUnit` = `12.1.6`
- `NStack.Core` = `0.12.0`

### 6. The failing test class (`Conformance/XtermEscapeSequenceTests.cs`)
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace XtermSharp.Net.Tests.Conformance;

public sealed class XtermEscapeSequenceTests
{
    private static readonly TerminalHarness Harness = new();

    private static string FixtureDir =>
        Path.Combine(AppContext.BaseDirectory, "XtermEscapeSequences");

    public static IEnumerable<object[]> Cases()
    {
        var dir = FixtureDir;
        if (!Directory.Exists(dir)) { yield break; }
        foreach (var inPath in Directory.GetFiles(dir, "*.in").OrderBy(p => p, StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(inPath);
            var textPath = Path.Combine(dir, name + ".text");
            if (!File.Exists(textPath)) { continue; }
            yield return new object[] { name };
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EscapeSequence_MatchesXterm(string name) { /* ... */ }
}
```
- `Cases()` is `public static` returning `IEnumerable<object[]>` — standard xUnit v3 MemberData shape.
- `FixtureDir` resolves under `AppContext.BaseDirectory` (so fixtures must be copied to the output).

### 7. TerminalHarness.cs (`TerminalHarness.cs`) — the shared harness
- `public void Feed(string text)` / `Feed(byte[])`, `SendResponse(string)`, `List<byte[]> Sent`,
  `string Responses`, `Terminal Terminal`, `IBufferLine Line(int)`, `BufferCell Cell(int,int)`,
  `int CursorX/CursorY/Cols/Rows`, `string[] Screen()`, `int ScrollbackCount`.
- Constructor: `new TerminalHarness(TerminalOptions options = null)`; default options = 80 cols x 25
  rows, `ConvertEol=true`, `Scrollback=1000`.

### 8. Observed symptoms (exact)
- `dotnet build ... -c Release` → **Build succeeded, 0 Warning(s), 0 Error(s)**.
- `dotnet test ... --no-build` → for **both** net8.0 and net10.0:
  `"No test is available in ...XtermSharp.Net.Tests.dll. Make sure that test discoverer & executors
  are registered and platform & framework version settings are appropriate and try again."`
- `dotnet test ... --filter FullyQualifiedName~XtermEscapeSequenceTests` →
  `Failed XtermEscapeSequenceTests.EscapeSequence_MatchesXterm [FAIL] / Error Message: No data found
  for XtermSharp.Net.Tests.Conformance.XtermEscapeSequenceTests.EscapeSequence_MatchesXterm`.
- Fixtures exist in source but **count 0** in `bin/Release/net10.0/XtermEscapeSequences` (copy-items
  not emitting).
- The generated `obj/Release/net10.0/XunitAutoGeneratedEntryPoint.cs` is present and references
  `Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run`.

### 9. Constraints (do NOT violate)
- **Pin `xunit.v3` strictly to `3.2.2`** across all test projects — `Avalonia.Headless.XUnit 12.1.6`
  throws `MissingMethodException` against xUnit 4.x.
- Keep `net8.0;net10.0` multi-targeting.
- The engine test project must remain **UI-free** (no Avalonia reference).

---

## What I need answered

1. **Why "No test is available" with xUnit v3 + VSTest adapter.** The xUnit v3 MSBuild targets
   (`xunit.v3.core.mtp-off`) hard-error when `<OutputType>` is not `Exe` and require an app host
   (`XunitAutoGeneratedEntryPoint`). Distinguish "no test files discovered" from "no discoverer/executor
   registered". Which exact package set makes VSTest discover tests: `xunit.v3.mtp-off 3.2.2`,
   `xunit.v3.runner.inproc.console`, `xunit.runner.visualstudio 4.0.1`, `Microsoft.NET.Test.Sdk 18.12.0`?
   Is `Avalonia.Headless.XUnit` required or harmful for a UI-free engine test project?

2. **Why `[Theory]` + `[MemberData(nameof(Cases))]` reports "No data found".** How does xUnit v3
   discover member-data providers; is `IEnumerable<object[]>` from a `public static` method picked up;
   can `ImplicitUsings` being disabled (forcing manual `System.Collections.Generic`/`System.Linq`)
   break the MemberData return type or the `[Theory]` attribute?

3. **Minimal correct `XtermSharp.Net.Tests.csproj` for xUnit v3 (no Avalonia).** Diff the broken
   library csproj against the working parent csproj: `OutputType`, `TargetFrameworks`,
   `ImplicitUsings`/`Nullable`, exact `PackageReference` set/ordering, and whether `GenerateDocumentationFile`
   interferes. Provide a verified-good csproj skeleton.

4. **Reliably copy `Fixtures/` into the output directory** so `AppContext.BaseDirectory` resolves them
   at runtime, and why the current `CopyToOutputDirectory="PreserveNewest"` items emit count 0. Cover
   `Content` vs `None` vs `EmbeddedResource`, glob patterns, and `PreserveNewest`/`CopyLocal`.

5. **Clean end-to-end verification recipe** for the library test project alone:
   `dotnet build` → `dotnet test --no-build --filter FullyQualifiedName~XtermEscapeSequenceTests`,
   and how to confirm the theory data is actually discovered (expected: N cases passed/skipped, not
   "No data found").

### Reference Links

* [Microsoft Learn: xUnit.net v3 (MTP) — test projects must be executable (`<OutputType>Exe</OutputType>`)](https://learn.microsoft.com/en-us/dotnet/standard/testing/xunit-mtp)
* [xUnit.net v3 documentation](https://xunit.net/docs/)
* [xUnit Theory and MemberData](https://xunit.net/docs/getting-started/theory)
* [Microsoft Learn: Central Package Management (`Directory.Packages.props`)](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management)
* [Microsoft Learn: NuGet MSBuild Targets reference](https://learn.microsoft.com/en-us/nuget/reference/msbuild-targets)

Verified empirically on this host (pwsh; .NET 10 SDK; runtimes **8.0.34–10.0.15 installed**).
Final state: `dotnet build -c Release` → 0 warnings/0 errors; `dotnet test` →
**Test Run Successful, 76 passed / 0 failed on both net8.0 and net10.0**, stable across 9
consecutive runs (deterministic).

There were **three** distinct problems. The first two are the "discovery" blockers; the third is a
latent race that produced spurious failures once discovery worked. **None of the 21–23 failures
were genuine engine gaps** — they were race artifacts, and all 76 pass after the fixes.

---

#### Problem 1 — "No data found" (and the cascade to "No test is available")

**Root cause: fixture directory mismatch.** MSBuild copies the `Fixtures\**` items preserving their
relative folder, so files land at `<out>/Fixtures/XtermEscapeSequences/`. But `FixtureDir`
resolved `Path.Combine(AppContext.BaseDirectory, "XtermEscapeSequences")` (no `Fixtures\` prefix).
`Directory.Exists(dir)` was false → `Cases()` `yield break` (0 rows) → the `[Theory]` had 0 data
rows → xUnit v3 materialized 0 test cases → VSTest reported **"No test is available"** (0 cases
discovered) and, forced with `--filter`, the single theory method failed with **"No data found"**.
Both symptoms share this one root cause.

**Fix** (`Conformance/XtermEscapeSequenceTests.cs`):
```csharp
private static string FixtureDir =>
    Path.Combine(AppContext.BaseDirectory, "Fixtures", "XtermEscapeSequences");
```
Verified: `bin/Release/net10.0/Fixtures/XtermEscapeSequences/` holds 164 files (76 `.in` + 76
`.text` + 4 extra note/html files); `bin/Release/net10.0/XtermEscapeSequences/` is empty. The
existing `<None Include="Fixtures\XtermEscapeSequences\**" CopyToOutputDirectory="PreserveNewest" />`
items were already correct — MSBuild preserves the `Fixtures\` prefix on copy.

#### Problem 2 — latent race on the shared `static Harness` (spurious failures)

`XtermEscapeSequenceTests` held `private static readonly TerminalHarness Harness = new();`. xUnit v3
runs the 76 theory cases in parallel by default, so all cases shared ONE `Terminal` instance and
raced on `Feed`/`Screen`/`SendResponse`. The engine is not thread-safe (documented), so concurrent
cases corrupted each other's buffer state → **non-deterministic failures**.

Evidence: the failing set differed between TFMs (net8.0: 23 failed, net10.0: 21 failed) and the
count varied run-to-run. After isolating the harness per test, all 76 pass deterministically.

**Fix** (`Conformance/XtermEscapeSequenceTests.cs`): instance field so xUnit's per-invocation
test-class instance gets its own harness:
```csharp
private readonly TerminalHarness Harness = new();
```

#### Problem 3 — defensive csproj hardening

`src/XtermSharp.Net/Directory.Build.props` defines a singular
`<TargetFramework>net10.0</TargetFramework>` that leaks into the multi-targeted test project. The
build tolerated it (plural `$(TargetFrameworks)` wins), so it was **not fatal** — but the test
csproj was hardened anyway:

- `<TargetFramework />` before `<TargetFrameworks>` clears the inherited singular TFM, so
  `$(TargetFrameworks)` is the sole TFM driver for VSTest inner-build dispatch.
- `<RollForward>LatestMajor</RollForward>` so a `net8.0` test host rolls onto the installed .NET 10
  runtime if .NET 8 is ever absent (not needed here — 8.0.34 is installed).
- Kept `OutputType=Exe` (mandatory for xUnit v3), the 4 test packages (no Avalonia), and the
  `Fixtures\**` copy items.

`Avalonia.Headless.XUnit` is correctly omitted (engine is UI-free; it would pull Avalonia/Skia and
register an unpumped `AvaloniaTestFramework`).

#### Verification recipe (confirmed)

```bash
dotnet build tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release      # 0/0
dotnet test  tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release --no-build
# -> Test Run Successful. Total tests: 76. Passed: 76   (both net8.0 and net10.0)
```

Run 9× → identical 152 passed / 0 failed (76 × 2 TFMs). Deterministic.

#### Gotchas discovered

- **Avoid pinning `-f net10.0`/`-f net8.0`** on `dotnet test`: it triggers a hostfxr mismatch
  ("required library hostfxr.dll could not be found in ...host\fxr\10.0.16") — VSTest picks a
  missing fxr. The default multi-TFM run (no `-f`) works.
- The console logger emits ANSI color codes around `Passed`/`Failed`; when parsing logs, strip
  `\x1b[...m` first and count per-case lines rather than grepping the summary (the ANSI strip can
  eat digits in "Total tests: 76").
- The 23 fixture names that failed under the race (RI, FF, CAN, CNL, SUB, CUU, CUD, CUP,
  RI_scroll, all `DECSTBM_*`, DECSC/alt_screen_DECSC, CSI_s, bash_ls/zsh_ls_color, simple_string,
  all_printable) now pass — they were race artifacts, not engine gaps.