# question-xterm-conformance-testing.md

Deeper research file — copy into Gemini AI for web research.

### Question

The standalone library repo `github.com/sokol-44/XtermSharp.Net` must prove terminal
emulation fidelity for the extracted engine.

Parent repo evidence: xterm.js escape-sequence conformance fixtures (76 cases) kept in
`tests/CsSshClient.Terminal.Tests/XtermEscapeSequences/`, vttest-style scenarios (charset,
cursor, screen, reports/editing, ncurses regressions, putty regressions, wide chars, etc.),
fuzz crash regression tests, and `docs/terminal-compatibility.md`.

Generate a deep research answer covering:
1. Recommended CI conformance strategy for the standalone lib: running the xterm.js fixture
   suite, vttest harness (and/or xterm.js itself as oracle) against `XtermSharp.Net` engine, and
   whether to re-run the existing fuzz seeds/campaigns there.
2. How to wire the conformance fixtures / vttest scenarios as automated tests in the new repo
   (paths, project layout, test frameworks: xUnit v3 + Avalonia headless for render tests).
3. Performance/DoS regression tests worth porting (count clamping, buffer bounds).
4. How to express the compatibility matrix for library consumers (versions, flags).

### Answer

A three-tier verification pipeline separates fast deterministic unit execution on every pull request from heavy external oracle checks and coverage-guided fuzzing, ensuring `XtermSharp.Net` proves behavioral parity without slowing down normal `.NET` builds.

## 1. Recommended CI Conformance Strategy

### Tier 1: Deterministic Engine Suite on Every PR (`dotnet test`)

Run all 76 ported `xterm.js` escape-sequence fixtures, your `vttest`-style behavioral suites (charsets, cursor movement, margins, DSR/DA reports, editing, `ncurses`/PuTTY regressions, East Asian wide characters), and minimized fuzz crash seeds directly inside `XtermSharp.Net.Tests` on every push and PR across Windows and Linux runners. Because these assertions test the headless byte stream (`Feed(ReadOnlySpan<byte>)`) against cell-grid state, cursor coordinates, and emitted `OnData` response bytes, the entire suite executes in seconds without external runtimes.

### Tier 2: `@xterm/headless` as a Differential Oracle (Nightly & Fixture Updates)

Rather than invoking Node.js on every commit, run [`@xterm/headless`](https://www.npmjs.com/@xterm/xterm) (the Node.js build of xterm.js that shares the exact parser and buffer engine with browser xterm.js) in a scheduled nightly GitHub Actions workflow (`oracle-diff.yml`) and a `workflow_dispatch` job whenever fixtures change:

* **Golden Snapshot Generation:** Feed identical raw byte streams into `@xterm/headless` and serialize normalized grid state (codepoints, cell widths, SGR flags, foreground/background colors, cursor `(X, Y)`, scrollback count, and `onData` responses) to JSON golden files—following the cross-implementation conformance pattern used by [`gitpod-io/xterm-go`](https://github.com/gitpod-io/xterm-go) and [`@termless`](https://npm.io/package/@termless/vt220).
* **Explicit Divergence Allowlist:** Maintain a version-controlled `known-divergences.json` file documenting intentional deviations from upstream `xterm.js` (for example, stricter `OSC 52` clipboard defaults or disabled `XTWINOPS` window resizing) so CI fails only on *unexplained* behavioral drift.

### Tier 3: Automated `esctest2` / `vttest` PTY Harness & Fuzz Campaigns

* **Automated Terminal Conformance (`esctest2` + `vttest`):** Thomas Dickey's [`vttest`](https://invisible-island.net/vttest/) ([source snapshots](https://github.com/ThomasDickey/vttest-snapshots)) is interactive and menu-driven, making raw screen scraping brittle in CI. Keep your C# port of the `vttest` scenarios as your primary regression gate, and complement it on Linux CI with [`esctest2`](https://github.com/ThomasDickey/esctest2) (the automated unit-test suite maintained by Thomas Dickey and used in [Ghostty's CI](https://ghostty.org/docs/install/release-notes/1-4-0) to verify cursor movement within margins, tab stops, character sets, and mode reports). Host `XtermSharp.Net` behind a small .NET PTY harness (`openpty`/`forkpty` on Linux) and run `esctest2.py --expected-terminal=xterm --max-vt-level=4`. Implementing `DECRQCRA` (Request Checksum of Rectangular Area) and `DECXCPR` in the engine allows `esctest2` to verify screen contents directly via terminal reports.
* **Fuzzing Strategy (Replay in PRs, Campaigns on Schedule):** Do **not** run live AFL++ fuzzing inside PR gates. Instead:
1. Minimize every historical crash reproducer and corpus seed using [`SharpFuzz`](https://github.com/metalnem/sharpfuzz) (`afl-tmin`) and commit those small binary inputs into `tests/XtermSharp.Net.Tests/Fixtures/FuzzCorpus/`. Replay the entire corpus via `[Theory]` in `dotnet test` on every PR—corpus replay is cross-platform and finishes in milliseconds.
2. Run a time-boxed (15–30 minute) [`SharpFuzz`](https://github.com/metalnem/sharpfuzz) + AFL++ campaign in a weekly Linux workflow (`fuzz-campaign.yml`) using a VT/CSI/OSC/DCS token dictionary. Extracting `XtermSharp.Net` changes assembly boundaries and buffer invariants, so a fresh campaign against the standalone DLL validates the newly exposed public API surface.



---

## 2. Project Layout & Test Wiring (`xUnit v3` + `Avalonia.Headless`)

### Decouple the Headless Engine from Avalonia

Split the repository into a pure-C# headless engine package (`XtermSharp.Net`, zero UI dependencies) and a thin UI integration package (`XtermSharp.Net.Avalonia`). That boundary lets CLI/server consumers use the emulator without pulling in Skia/Avalonia, and keeps parser/conformance tests free of UI dispatcher overhead.

```text
XtermSharp.Net/
├── Directory.Build.props                    # net10.0, Nullable=enable, TreatWarningsAsErrors=true
├── Directory.Packages.props                 # Central Package Management (pins xunit.v3 + Avalonia)
├── src/
│   ├── XtermSharp.Net/                      # Core VT parser, buffer, reflow, selection, key encoder
│   └── XtermSharp.Net.Avalonia/             # Avalonia control, glyph measurement, pointer/key bridge
├── tests/
│   ├── XtermSharp.Net.Tests/                # Executable xUnit v3 project (pure engine tests)
│   │   ├── Fixtures/
│   │   │   ├── XtermEscapeSequences/        # 76 ported xterm.js fixtures (.in + .expected.json)
│   │   │   └── FuzzCorpus/                  # Minimized AFL++/SharpFuzz crash seeds
│   │   ├── Conformance/
│   │   │   ├── XtermEscapeSequenceTests.cs
│   │   │   ├── VtTestCharsetTests.cs
│   │   │   ├── VtTestCursorAndScreenTests.cs
│   │   │   ├── VtTestReportsAndEditingTests.cs
│   │   │   └── Regressions/                 # Ncurses, Putty, WideChar tests
│   │   ├── Security/
│   │   │   └── ParserBoundsAndDosTests.cs
│   │   └── Fuzz/
│   │       └── FuzzCorpusReplayTests.cs
│   ├── XtermSharp.Net.Avalonia.Tests/       # Executable xUnit v3 + Avalonia.Headless render tests
│   │   ├── AssemblyInfo.cs
│   │   ├── TestApp.axaml
│   │   ├── TestApp.axaml.cs
│   │   └── Rendering/
│   │       ├── WideCharacterRenderTests.cs
│   │       └── SgrAndSelectionRenderTests.cs
│   └── XtermSharp.Net.Fuzz/                 # Standalone SharpFuzz target (net10.0 console exe)
├── tools/
│   └── xterm-oracle/                        # Node.js @xterm/headless golden generator & diff CLI
└── docs/
    └── terminal-compatibility.md

```

### Critical `xunit.v3` + Avalonia 12.1.6 Wiring Details

* **Pin `xunit.v3` to `3.2.2` when using official `Avalonia.Headless.XUnit` 12.1.6:** As tracked in [Avalonia issue #22510](https://github.com/AvaloniaUI/Avalonia/issues/22510), `Avalonia.Headless.XUnit` `12.1.x` compiles against `xunit.v3` `3.2.2` and fails at test discovery with a `MissingMethodException` on `TestIntrospectionHelper.GetTestCaseDetails` if NuGet resolves `xunit.v3` `4.0.x`. Pin `xunit.v3` (`3.2.2`) in `Directory.Packages.props`, or swap in Wiesław Šoltés's [`ProTest.Avalonia.Headless.XUnit.v4`](https://github.com/wieslawsoltes/ProTest) adapter if you want `xunit.v3` `4.x`.
* **Executable Test Projects (`xUnit v3`):** Per the [xUnit.net v3 migration guide](https://xunit.net/docs/getting-started/v3/migration) and [.NET 10 CLI guide](https://xunit.net/docs/getting-started/netcore/cmdline), `xunit.v3` test projects build as standalone executables (`<OutputType>Exe</OutputType>`) and run with `dotnet test` or directly via `dotnet run`.

```xml
<!-- Directory.Packages.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="Avalonia" Version="12.1.6" />
    <PackageVersion Include="Avalonia.Headless.XUnit" Version="12.1.6" />
    <PackageVersion Include="Avalonia.Skia" Version="12.1.6" />
    <PackageVersion Include="Avalonia.Themes.Fluent" Version="12.1.6" />
    <PackageVersion Include="xunit.v3" Version="3.2.2" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="3.0.2" />
    <PackageVersion Include="SharpFuzz" Version="2.2.0" />
  </ItemGroup>
</Project>

```

### Data-Driven Fixture Discovery (`XtermEscapeSequences/`)

Expose each of the 76 fixtures as a distinct xUnit theory row so TRX/GitHub Actions logs identify the exact failing sequence file rather than failing inside a monolithic loop:

```csharp
public sealed class XtermEscapeSequenceTests
{
    public static TheoryData<string> FixtureNames()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "XtermEscapeSequences");
        var data = new TheoryData<string>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.in").OrderBy(f => f, StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void Matches_XtermJs_Golden_State(string fixtureName)
    {
        var baseDir = Path.Combine(AppContext.BaseDirectory, "Fixtures", "XtermEscapeSequences");
        var inputBytes = File.ReadAllBytes(Path.Combine(baseDir, $"{fixtureName}.in"));
        var expected = TerminalSnapshot.Load(Path.Combine(baseDir, $"{fixtureName}.expected.json"));

        var terminal = new TerminalEngine(expected.Cols, expected.Rows, expected.Scrollback);
        var responses = new List<byte>();
        terminal.DataEmitted += span => responses.AddRange(span);

        terminal.Feed(inputBytes);

        var actual = TerminalSnapshot.Capture(terminal, responses);
        Assert.Equal(expected, actual);
    }
}

```

### Avalonia Headless Render & Input Tests

Configure `Avalonia.Headless.XUnit` per the [Avalonia Headless XUnit documentation](https://docs.avaloniaui.net/docs/testing/headless-xunit). Enable Skia (`UseHeadlessDrawing = false`) so `window.CaptureRenderedFrame()` produces real rasterized pixels for verifying CJK double-width cell alignment, underline styles (`4:1`–`4:5`), cursor styles, and selection inversion:

```csharp
// tests/XtermSharp.Net.Avalonia.Tests/AssemblyInfo.cs
using Avalonia.Headless.XUnit;
[assembly: AvaloniaTestFramework]

// tests/XtermSharp.Net.Avalonia.Tests/TestApp.axaml.cs
public sealed class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false
            });
}

```

---

## 3. Performance & DoS Regression Tests Worth Porting

Terminal engines process untrusted bytes from remote hosts (`cat` on binary files, malicious SSH banners, rogue escape sequences). Every parser/buffer DoS vector below should be codified in `ParserBoundsAndDosTests.cs` with strict wall-clock (`Stopwatch`) and allocation (`GC.GetAllocatedBytesForCurrentThread()`) ceilings:

| Attack Vector | Representative Sequence | Failure Mode Without Clamping | Required Engine Invariant & Assertion |
| --- | --- | --- | --- |
| **Unclamped Scroll / Line Insert-Delete** (`SU`, `SD`, `IL`, `DL`) | `\x1b[2147483647T`, `\x1b[2147483647S`, `\x1b[2147483647L`, `\x1b[2147483647M` | As documented in [xterm.js issue #6317](https://github.com/xtermjs/xterm.js/issues/6317), iterating `while (param--)` up to `Int32.MaxValue` executes 2.14 billion buffer splices and hangs for minutes. | Clamp count to active scroll region height (`scrollBottom - scrollTop + 1`). Must complete in under 5 ms with bounded allocations. |
| **Character Repeat & Shift Amplification** (`REP`, `ICH`, `DCH`, `ECH`) | `x\x1b[2147483647b`, `\x1b[2147483647@`, `\x1b[2147483647P`, `\x1b[2147483647X` | Highlighted in [David Leadbeater's ANSI terminal security research](https://dgl.cx/2023/09/ansi-terminal-security) (e.g., iTerm2 `REP` OOM), unclamped `Ps` causes multi-GB allocations or quadratic cell shifts. | Clamp `REP` to viewport cell count (or remaining row/screen capacity) and `ICH`/`DCH`/`ECH` to `cols - cursorX`. |
| **CSI Parameter Flood & Integer Overflow** | `\x1b[1;1;...(10,000 semicolons)...m` and `\x1b[99999999999999999999999999H` | Unbounded parameter lists exhaust heap; naive `int.Parse` throws `OverflowException` or wraps negative. | Cap parameter array (e.g., 32 parameters, matching [xterm.js parser limits](https://xtermjs.org/docs/guides/hooks/)) and saturate integers at `Int32.MaxValue`. |
| **Unterminated OSC / DCS / APC / PM / SOS Payloads** | `\x1b]2;` + 10 MB of non-`BEL`/non-`ST` bytes followed by `\x1b[Hok` | Unbounded string accumulation causes OOM and leaves parser stuck forever in string state. | Enforce configurable payload ceiling (`MaxOscPayloadBytes`, e.g., 1–4 MB), abort/ignore overflow cleanly, and recover immediately on next `ESC`/`CSI`. |
| **Tab-Stop & Column-Mode Thrashing** (`TBC`, `HTS`, `DECCOLM`, `DECALN`) | 1,000 cycles of `\x1b[?3h\x1b[?3l\x1b#8` + `Resize(1, 1)` to `Resize(500, 200)` | Off-by-one cursor clamping during 80/132 column switching or reflow throws `IndexOutOfRangeException`. | Cursor always stays within `[0, cols - 1]` and `[0, rows - 1]`; reflow on 10,000 lines completes under 50 ms. |
| **1-Byte Chunked UTF-8 & Escape Re-entrancy** | Any multi-byte emoji ZWJ / CJK + CSI stream fed via `span.Slice(i, 1)` | Split UTF-8 codepoints or escape intermediates corrupt surrogate pairs or drop sequence parameters. | Byte-at-a-time feeding must produce identical cell grid and `OnData` output to single-buffer feeding. |

---

## 4. Expressing the Compatibility Matrix for Library Consumers

Structure `docs/terminal-compatibility.md` after the sequence-grouped reference tables used by [xterm.js Supported Terminal Sequences](https://xtermjs.org/docs/api/vtfeatures/) and [Ghostty's VT capability documentation](https://ghostty.org/docs/install/release-notes/1-4-0). Consumers integrating `XtermSharp.Net` into an SSH client, multiplexer, or TUI test runner need four concrete pieces of information:

### A. Emulation Profile & Device Identification Responses

State the exact `TERM` target and verbatim query replies up front:

* **Advertised `TERM`:** `xterm-256color` (VT100 / VT102 / VT220 core + xterm extensions).
* **Primary Device Attributes (`DA1`, `CSI c` / `CSI 0 c`):** Document the exact response string (e.g., `\x1b[?62;1;2;6;7;8;9;15;18;21;22c`) and which capability flags are advertised.
* **Secondary Device Attributes (`DA2`, `CSI > c`):** Document terminal type code and firmware version encoding.
* **`XTVERSION` (`CSI > 0 q`):** `\x1bP>|XtermSharp.Net(<SemVer>)\x1b\\`.
* **Mode Queries (`DECRQM`, `CSI ? Ps $ p`):** Document that `DECRQM` accurately reports `1` (set), `2` (reset), `3` (permanently set), `4` (permanently reset), or `0` (not recognized) so modern TUI frameworks (`vim`, `neovim`, `tmux`, `ratatui`, `Spectre.Console`) can probe features dynamically without hardcoded terminal-name heuristics.

### B. Sequence Support Tables (Grouped by Grammar Class)

Organize supported sequences into separate tables for **C0 / C1**, **ESC**, **CSI**, **DEC Private Modes (`DECSET`/`DECRST`)**, **SGR**, **OSC**, and **DCS / APC**, using standardized status badges and linking each row to its test suite:

| Sequence | Mnemonic | Description | Status | Proving Test Suite |
| --- | --- | --- | --- | --- |
| `CSI Ps ; Ps H` | `CUP` | Cursor Position | Supported | `VtTestCursorAndScreenTests` |
| `CSI Ps ; Ps r` | `DECSTBM` | Set Top and Bottom Margins | Supported | `VtTestCursorAndScreenTests` |
| `CSI ? 2004 h/l` | `DECSET` | Bracketed Paste Mode | Supported | `XtermEscapeSequenceTests` |
| `CSI ? 2026 h/l` | `DECSET` | Synchronized Output Update | Supported / Ignored | `VtTestReportsAndEditingTests` |
| `SGR 38:2::R:G:B` | `SGR` | ITU T.416 Colon-Delimited TrueColor | Supported | `XtermEscapeSequenceTests` |
| `SGR 4:0`..`4:5` | `SGR` | Styled Underlines (curly, dotted, dashed) | Parsed (Engine) / Rendered (Avalonia) | `SgrAndSelectionRenderTests` |
| `OSC 8 ; params ; URI ST` | `OSC 8` | Explicit Hyperlinks | Supported (Cell Metadata) | `XtermEscapeSequenceTests` |
| `OSC 52 ; Pc ; Pd ST` | `OSC 52` | Clipboard Manipulation | Opt-In (`Disabled` by default) | `ParserBoundsAndDosTests` |
| `CSI Ps ; Ps ; Ps t` | `XTWINOPS` | Window Manipulation | Safe No-Op (Reports Opt-In) | `ParserBoundsAndDosTests` |

### C. Runtime Configuration & Security Policy Matrix (`TerminalOptions`)

Explicitly map every option on `TerminalOptions` to its default value, security rationale, and behavioral effect:

| Option Property | Default | Effect & Security Rationale |
| --- | --- | --- |
| `ClipboardPolicy` (`OSC 52`) | `ClipboardAccess.Disabled` | Prevents untrusted remote output from reading or overwriting the local system clipboard unless explicitly enabled by the host app. |
| `AllowWindowOps` (`XTWINOPS`) | `false` | Blocks remote window resize/move/title-read attacks while permitting safe metric queries if opted in. |
| `MaxOscPayloadBytes` | `1_048_576` (1 MiB) | Caps `OSC`/`DCS`/`APC` accumulation to prevent memory exhaustion on unterminated control strings. |
| `EnableC1Controls` | `true` (UTF-8 aware) | Clarifies how 8-bit C1 bytes (`0x80`–`0x9F`) interact with UTF-8 multi-byte decoding. |
| `EastAsianAmbiguousWidth` | `AmbiguousWidth.Narrow` (`1`) | Controls whether Unicode East Asian Ambiguous codepoints occupy 1 or 2 grid cells (must match host font metrics). |

### D. Release & Ecosystem Compatibility Matrix

Publish a top-level compatibility table in `README.md` and `docs/terminal-compatibility.md` linking package versions to runtime targets and conformance baselines:

| `XtermSharp.Net` Version | Target Framework | `Avalonia` Version (`XtermSharp.Net.Avalonia`) | Upstream `xterm.js` Oracle Baseline | Conformance Gate Status |
| --- | --- | --- | --- | --- |
| `1.0.x` | `net10.0` | `12.1.6` (`xunit.v3` `3.2.2`) | `6.0.0` | `76/76` xterm fixtures, `vttest` core, `SharpFuzz` corpus clean |

