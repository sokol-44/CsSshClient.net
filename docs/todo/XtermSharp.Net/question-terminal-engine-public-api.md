# question-terminal-engine-public-api.md

Deeper research file — copy into Gemini AI for web research.

### Question

The new library repo `github.com/sokol-44/XtermSharp.Net` (packages `XtermSharp.Net` and
`XtermSharp.Net.Avalonia`) is derived from the vendored terminal engine and will be consumed
like `SSH.NET` / `Avalonia` libraries.

The public API surface of the engine (types currently under `namespace XtermSharp` such as
`Terminal`, `BufferSet`, `BufferLine`, `EscapeSequenceParser`, `InputHandler`,
`ITerminalDelegate`, `TerminalOptions`, services `SearchService`, `SelectionService`) is
currently shaped for internal/private use of the parent app.

Generate a deep research answer covering:
1. Recommended public API design for a first stable version of this engine library (what should
   be public: `Terminal` ctor + methods, delegates/events, buffer accessors, reflow API,
   search API, options).
2. SemVer strategy for the `XtermSharp.Net` package (when to introduce breaking namespace /
   member renames like `XtermSharp` -> `XtermSharp.Net`) and how to manage breaking changes
   with `Microsoft.CodeAnalysis.PublicApiAnalyzers` + `PublicApiTracking` baselines.
3. Backward-compatibility approaches for a fork that already ships under the old `XtermSharp`
   namespace to downstream consumers (shim package / `InternalsVisibleTo` scope / beta versions).
4. API documentation requirements for the NuGet package (XML docs, `<GenerateDocumentationFile>`,
   warnings-as-errors policy for public members).

### Answer

### Architectural Summary & Visibility Boundary

For `XtermSharp.Net` to function as a reusable, low-level terminal emulation engine alongside UI hosts like `XtermSharp.Net.Avalonia` and transport libraries like `SSH.NET`, its public contract must separate **state-machine internals** from **consumer-facing terminal state and I/O**.

| Component / Area | Recommended Visibility | Target Role in `1.0.0` |
| --- | --- | --- |
| `Terminal`, `TerminalOptions` | `public` | Core engine lifecycle, VT/PTY input ingestion, resize, and configuration |
| `ITerminalDelegate`, `TerminalDelegate` | `public` | High-throughput UI host callbacks (cursor, title, bell, PTY write-back) |
| `ITerminalBuffer`, `IBufferLine`, `BufferCell` | `public` (read-only views) | Safe viewport/scrollback rendering without exposing mutable ring-buffer state |
| `SearchService`, `SelectionService` | `public` (facade/service) | Text search and selection management decoupled from UI rendering |
| `BufferSet`, `CircularList<T>` | `internal` | Mutable normal/alternate buffer switching and scrollback storage |
| `EscapeSequenceParser`, `InputHandler` | `internal` | VT/ANSI/OSC/CSI parser state machines and escape dispatch tables |

---

### 1. Recommended Public API Design for `1.0.0`

#### Core `Terminal` Constructors, I/O, and State

* **Constructors:** Provide both an event-friendly constructor for headless/`SSH.NET` consumers and a delegate-backed constructor for UI controls (`XtermSharp.Net.Avalonia`):
```csharp
namespace XtermSharp.Net;

public sealed class Terminal
{
    public Terminal(TerminalOptions? options = null);
    public Terminal(ITerminalDelegate terminalDelegate, TerminalOptions? options = null);

    // Dimensions & terminal modes
    public int Cols { get; }
    public int Rows { get; }
    public string Title { get; }
    public bool ApplicationCursor { get; }
    public bool ApplicationKeypad { get; }
    public bool BracketedPasteMode { get; }
    public bool CursorVisible { get; }

    // Read-only buffer & companion services
    public ITerminalBuffer Buffer { get; }
    public SelectionService Selection { get; }
    public SearchService Search { get; }

    // PTY -> Terminal ingestion (prefer ReadOnlySpan<byte> for zero-alloc SSH.NET streams)
    public void Feed(ReadOnlySpan<byte> data);
    public void Feed(byte[] buffer, int offset, int count);
    public void Feed(string text);

    // Terminal / UI -> PTY write-back
    public void Send(ReadOnlySpan<byte> data);
    public void Send(string text);

    // Viewport & lifecycle
    public void Resize(int cols, int rows);
    public void Reset();
    public void SoftReset();
    public void ScrollLines(int lines);
    public void ScrollToTop();
    public void ScrollToBottom();
}

```


* **Keep `EscapeSequenceParser` and `InputHandler` `internal`:** Exposing parser internals prevents future zero-allocation `ReadOnlySpan<byte>` state-machine optimizations without introducing breaking changes.

#### Delegates and Events (Dual Notification Model)

* **Interface + Virtual Base Class:** C# interfaces cannot add members in `1.x` without breaking implementers unless Default Interface Implementations (DIM) are used everywhere. Ship `ITerminalDelegate` alongside an abstract/virtual `TerminalDelegate` base class so `XtermSharp.Net.Avalonia` can override only what it needs:
```csharp
public interface ITerminalDelegate
{
    void Send(ReadOnlySpan<byte> data);
    void ShowCursor(bool show);
    void SetTerminalTitle(string title);
    void SetTerminalIconName(string iconName);
    void SizeChanged(int cols, int rows);
    void Bell();
    void ClipboardCopy(string text); // OSC 52
}

```


* **Standard .NET Events on `Terminal`:** Mirror key callbacks (`DataSent`, `TitleChanged`, `BellRang`, `Resized`, `BufferUpdated`) as standard `EventHandler<T>` events so headless `SSH.NET` consumers do not need to implement a UI delegate.

#### Buffer Accessors (Read-Only Projection Over `BufferSet`)

* **Hide `BufferSet` mutations:** Expose `ITerminalBuffer` and `IBufferLine` (or `readonly struct` cell snapshots) using explicit **0-based** coordinates documented across all members:
```csharp
public interface ITerminalBuffer
{
    bool IsAlternateBuffer { get; }
    int Cols { get; }
    int Rows { get; }
    int ScrollbackCount { get; }
    int ViewportY { get; }
    int CursorX { get; }
    int CursorY { get; }
    IBufferLine GetLine(int rowIndex);
}

public interface IBufferLine
{
    int Length { get; }
    bool IsWrapped { get; }
    BufferCell this[int columnIndex] { get; }
    string TranslateToString(bool trimRight = true, int startColumn = 0, int? endColumn = null);
}

```



#### Reflow, Search, Selection, and `TerminalOptions`

* **Reflow API:** Trigger soft-wrap reflow automatically inside `Terminal.Resize(int cols, int rows)` when `TerminalOptions.ReflowOnResize` is `true` and the active buffer is the normal buffer (never reflow the alternate screen buffer used by full-screen TUI apps like `vim` or `htop`). Expose `IBufferLine.IsWrapped` so UI hosts and tests can inspect soft-wrapped boundaries.
* **Search API (`SearchService`):** Expose `FindNext`, `FindPrevious`, and `FindAll` returning immutable `readonly record struct SearchResult(int Row, int Column, int Length, string MatchedText)` values configured via `SearchOptions` (`CaseSensitive`, `WholeWord`, `Regex`).
* **Selection API (`SelectionService`):** Expose `HasSelection`, `SelectedText`, `Select(int col, int row, int length)`, `SelectLines(int startRow, int endRow)`, `SelectAll()`, `ClearSelection()`, and `SelectionChanged`.
* **Options (`TerminalOptions`):** Keep as a mutable options object with safe defaults: `Cols = 80`, `Rows = 24`, `Scrollback = 1000`, `TabStopWidth = 8`, `ConvertEol = false`, `TermName = "xterm-256color"`, `ReflowOnResize = true`, and `AllowOsc52Clipboard = false` (disabled by default for security).

---

### 2. SemVer Strategy & API Tracking Baselines

#### Semantic Versioning (`SemVer 2.0.0`) Plan

Per the [.NET Library Guidance on Versioning](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/versioning) and [Breaking Changes](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/breaking-changes):

* **Pre-1.0 Stabilization (`0.1.0` → `0.x.y` or `1.0.0-preview.x`):** Execute the namespace migration (`XtermSharp` → `XtermSharp.Net`), `internal` visibility tightening, and delegate refactoring **before** tagging `1.0.0`. Under SemVer 2.0.0, `0.MINOR.0` permits breaking restructuring while `0.MINOR.PATCH` remains strictly bug-fix compatible.
* **Post-1.0 Stability (`1.0.0`+):** Treat `XtermSharp.Net` as a low-level building-block library. Any namespace rename, removal of a public type/member, addition of an interface member without DIM, or change to default parameter values requires a `MAJOR` (`2.0.0`) release.
* **Co-versioning `XtermSharp.Net.Avalonia`:** Keep `XtermSharp.Net` and `XtermSharp.Net.Avalonia` synchronized on `MAJOR.MINOR` releases so UI control updates align with engine capabilities.

#### Enforcing API Baselines with `Microsoft.CodeAnalysis.PublicApiAnalyzers`

Configure [Microsoft.CodeAnalysis.PublicApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md) in `Directory.Build.props` so every public API change requires explicit review in source control:

```xml
<Project>
  <PropertyGroup>
    <PublicApiTracking>true</PublicApiTracking>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.PublicApiAnalyzers" Version="3.11.0" PrivateAssets="all" />
  </ItemGroup>
</Project>

```

1. **Baseline Files:** Maintain `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` in each packable project root (with `#nullable enable` on line 1 and entries sorted ordinally to prevent merge conflicts).
2. **Diagnostic Enforcement (`.editorconfig`):**
* `RS0016` (`error`): Fails the build if a new `public` type or member is not declared in `PublicAPI.Unshipped.txt`—preventing accidental exposure of internal types.
* `RS0017` (`error`): Fails the build if a symbol in `PublicAPI.Shipped.txt` is deleted or has its signature altered.
* `RS0026` / `RS0027` (`error` post-`1.0.0`): Catches source-breaking overload ambiguities and optional-parameter additions.
* `RS0036` / `RS0037` (`error`): Ensures every public API entry specifies explicit nullability annotations.


3. **Release Promotion Workflow:** When cutting a release tag (e.g., `1.0.0` or `1.1.0`), move all entries from `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt` and leave `PublicAPI.Unshipped.txt` empty.
4. **Pair with SDK Package Validation:** Also enable MSBuild [Package Validation](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator) (`<EnablePackageValidation>true</EnablePackageValidation>` + `<PackageValidationBaselineVersion>1.0.0</PackageValidationBaselineVersion>`) to verify binary IL compatibility across multi-targeted TFMs during `dotnet pack`.

---

### 3. Backward-Compatibility Approaches for Existing `namespace XtermSharp` Consumers

#### Critical CLR Limitation: `[TypeForwardedTo]` Does Not Rename Namespaces

In .NET, `[assembly: TypeForwardedTo(typeof(XtermSharp.Terminal))]` (see [Type forwarding in the CLR](https://learn.microsoft.com/en-us/dotnet/standard/assembly/type-forwarding)) forwards an **identical fully-qualified type name** from an old assembly (`XtermSharp.dll`) to a new assembly (`XtermSharp.Net.dll`). It **cannot** map `XtermSharp.Terminal` to `XtermSharp.Net.Terminal`.

Depending on how many downstream consumers already depend on the fork, choose one of three strategies:

| Strategy | Binary Compat | Source Compat | Best When |
| --- | --- | --- | --- |
| **1. `XtermSharp.Net.Compat` Adapter Shim Package** | Recompile needed | High (warnings only) | You want a clean `XtermSharp.Net` namespace while giving existing consumers a 1-release migration window |
| **2. Keep `namespace XtermSharp` + `[TypeForwardedTo]**` | Full (drop-in) | Full (zero edits) | Downstream consumers have compiled plugins/libraries bound to `XtermSharp.dll` that cannot be recompiled |
| **3. Pre-1.0 Clean Break (`0.x` / `-rc`)** | Breaking | Breaking | Existing consumers are only on pre-release/unlisted builds or internal mono-repos |

* **Implementing Strategy 1 (Recommended Transitional Shim):** Ship a separate `XtermSharp.Net.Compat` (or legacy `XtermSharp`) package referencing `XtermSharp.Net` that exposes `[Obsolete]` subclasses/wrappers in `namespace XtermSharp`:
```csharp
namespace XtermSharp;

[Obsolete("Use XtermSharp.Net.Terminal instead. This compatibility shim will be removed in 2.0.0.", error: false)]
public class Terminal : XtermSharp.Net.Terminal
{
    public Terminal(ITerminalDelegate terminalDelegate, TerminalOptions? options = null)
        : base(terminalDelegate, options) { }
}

```


* **Scoping `InternalsVisibleTo`:**
* Grant `[assembly: InternalsVisibleTo("XtermSharp.Net.Avalonia")]` and `[assembly: InternalsVisibleTo("XtermSharp.Net.Tests")]` **only** (include `PublicKey=...` if assemblies are strong-named).
* Never grant `InternalsVisibleTo` to downstream consumer apps.
* Because `XtermSharp.Net.Avalonia` is an external NuGet package boundary, enable **Internal API tracking** (`InternalAPI.Shipped.txt` / `InternalAPI.Unshipped.txt`, rules `RS0051`–`RS0058` in [PublicApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md)) so internal changes never accidentally break `XtermSharp.Net.Avalonia` across minor updates.



---

### 4. NuGet API Documentation & Compiler Warning Policy

#### MSBuild Configuration (`Directory.Build.props`)

Per the [C# XML Documentation Comments Guide](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/xmldoc/) and [NuGet Package Compatibility & Packaging Rules](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/nuget-package-compatibility-rules), configure documentation generation, strict warning enforcement, and SourceLink symbols in `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AnalysisLevel>latest-recommended</AnalysisLevel>

    <!-- Generate XML docs (automatically packed into .nupkg lib/<tfm>/ by .NET SDK) -->
    <GenerateDocumentationFile>true</GenerateDocumentationFile>

    <!-- Enforce documentation & compiler cleanliness on all packable libraries -->
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <WarningsAsErrors>$(WarningsAsErrors);CS1591;CS1573;CS1574;CS1587</WarningsAsErrors>

    <!-- SourceLink & symbol package (.snupkg) for consumer debugging -->
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>
  </PropertyGroup>
</Project>

```

* **Test & Sample Override:** In `*.Tests.csproj` and sample projects, disable `CS1591` (`<NoWarn>$(NoWarn);CS1591</NoWarn>`) so test fixtures do not require XML doc headers.
* **Warning Codes to Enforce:**
* `CS1591`: Missing XML comment for publicly visible type or member.
* `CS1573`: Parameter has no matching `<param>` tag in the XML comment.
* `CS1574`: XML comment has a `cref` attribute that could not be resolved (catches stale references after renames).
* `CS1587`: XML comment is not placed on a valid language element.


* **Domain-Specific Documentation Checklist for Terminal Engines:**
* **Coordinate Indexing:** Explicitly state in `<summary>` and `<param>` tags whether row/column indices are **0-based** (buffer/viewport APIs) or **1-based** (VT/CSI escape parameters).
* **Thread Safety:** Document concurrency rules on `Terminal` (e.g., whether `Feed(...)` from an `SSH.NET` background reader thread requires synchronization with UI `Buffer` reads in `XtermSharp.Net.Avalonia`).
* **Encoding & Ownership:** Document UTF-8 incomplete multi-byte sequence buffering across consecutive `Feed(ReadOnlySpan<byte>)` calls.

