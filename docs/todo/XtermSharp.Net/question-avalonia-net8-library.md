# question-avalonia-net8-library.md

Deeper research file — copy into Gemini AI for web research.

### Question

We are packaging a terminal control (SkiaSharp rendering, 60 FPS DispatcherTimer, headless
rendering) derived from Avalonia 12.1.6 as a reusable library in the new repo
`github.com/sokol-44/XtermSharp.Net` (package `XtermSharp.Net.Avalonia`, part of the
`XtermSharp.Net` solution).

The package must be consumable like an SSH.NET / Avalonia library: class library, dependencies
on Avalonia + Avalonia.Skia + SkiaSharp, control usable from arbitrary Avalonia apps on
`net8.0` and `net10.0`.

Generate a deep research answer covering:
1. How to correctly author a .NET class library project for Avalonia (Avalonia + Avalonia.Skia
   PackageReferences, `AvaloniaResource`, control usage attributes, `UseSkia` requirement).
2. How to make the control work on both `net8.0` and `net10.0` (Avalonia 12.1.6 supports net8?).
3. How to headless-test such a control in a library test project (Avalonia.Headless.XUnit).
4. Naming/structure conventions so it can be consumed via NuGet like SSH.NET-style libraries.

### Answer

## 1. Authoring the Avalonia Class Library (`XtermSharp.Net.Avalonia`)

A reusable Avalonia control library must compile against Avalonia's core rendering abstractions without dragging desktop windowing backends (`Avalonia.Desktop`, `Avalonia.Win32`, `Avalonia.X11`, `Avalonia.Native`) into the dependency graph. Those platform hosts belong exclusively in the consuming executable.

### Minimal `.csproj` Configuration

Use the standard `Microsoft.NET.Sdk` with explicit references to `Avalonia` and `Avalonia.Skia`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>

    <!-- Library & NuGet packaging hygiene -->
    <IsPackable>true</IsPackable>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Avalonia" Version="12.1.6" />
    <PackageReference Include="Avalonia.Skia" Version="12.1.6" />
  </ItemGroup>

  <!-- Only for binary/non-XAML assets (fonts, shaders, JSON themes) -->
  <ItemGroup>
    <AvaloniaResource Include="Assets\**" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\XtermSharp.Net\XtermSharp.Net.csproj" />
  </ItemGroup>
</Project>

```

| Package | Version | Transitive Dependencies & Role |
| --- | --- | --- |
| **`Avalonia`** | `12.1.6` | Core UI tree, styling, `DispatcherTimer`, `DrawingContext`, and `Avalonia.BuildServices` (XAML/Resource MSBuild targets). |
| **`Avalonia.Skia`** | `12.1.6` | Exposes `ISkiaSharpApiLeaseFeature` and pulls `SkiaSharp` (at least `3.119.4`), `HarfBuzzSharp` (at least `8.3.1.3`), and Linux/Wasm native asset packages transitively. |
| **`Avalonia.Themes.Fluent`** | *Omit* | Do not force a theme package on a custom-rendered control; define self-contained control styles/defaults so consumers using Fluent, Simple, or Semi themes avoid dependency bloat. |

### `AvaloniaResource` vs. `AvaloniaXaml` Rules

* **Do not map `.axaml` files to `<AvaloniaResource>`:** In Avalonia 11 and 12, `Avalonia.BuildServices` automatically globs `**/*.axaml` into `<AvaloniaXaml>` items, compiles them to IL via XamlIL, and injects their outputs into `@(AvaloniaResource)` during `GenerateAvaloniaResourcesTask`. Manually adding `<AvaloniaResource Include="**\*.axaml"/>` causes duplicate resource/XAML compilation failures.
* **Reserve `<AvaloniaResource>` for static non-XAML files:** Use `<AvaloniaResource Include="Assets\**"/>` for embedded fallback monospace fonts (`.ttf`/`.otf`) or default terminal palette definitions loaded at runtime via `AssetLoader.Open(new Uri("avares://XtermSharp.Net.Avalonia/Assets/..."))`.

### Control Usage & XAML Authoring Attributes

Add assembly-level metadata in `Properties/AssemblyInfo.cs` so consumers can instantiate `TerminalControl` cleanly in XAML without manual `clr-namespace` or `using:` boilerplate:

```csharp
using Avalonia.Metadata;

// Allows <TerminalControl /> inside the standard Avalonia XML namespace
[assembly: XmlnsDefinition("https://github.com/avaloniaui", "XtermSharp.Net.Avalonia")]

// Also expose a dedicated library namespace with a default IDE prefix
[assembly: XmlnsDefinition("https://github.com/sokol-44/XtermSharp.Net", "XtermSharp.Net.Avalonia")]
[assembly: XmlnsPrefix("https://github.com/sokol-44/XtermSharp.Net", "xterm")]

```

For NativeAOT and trimmed consumer apps (`PublishTrimmed=true` / `PublishAot=true`), avoid unannotated reflection on control properties and ensure `TerminalControl` exposes a public parameterless constructor so XamlIL and compiled bindings resolve statically without linker warnings.

### Handling the `UseSkia` Requirement Safely

A class library cannot call `.UseSkia()` on `AppBuilder`—only the host application's `Program.cs` configures the rendering subsystem.

1. **Standard Desktop/Mobile Hosts:** `AppBuilder.Configure<App>().UsePlatformDetect()` already uses `Avalonia.Skia` by default across Windows (via ANGLE EGL with software fallback), macOS, Linux, iOS, Android, and WebAssembly.
2. **Defensive `ICustomDrawOperation` Leasing:** Access `SKCanvas` exclusively inside an `ICustomDrawOperation.Render(ImmediateDrawingContext context)` implementation via `ISkiaSharpApiLeaseFeature`, and handle `null` gracefully when running under a non-Skia backend (such as the default headless fake renderer or legacy Direct2D1):

```csharp
public void Render(ImmediateDrawingContext context)
{
    var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
    if (leaseFeature is null)
    {
        // Graceful fallback or no-op when host runs without Skia (e.g., default headless drawing)
        return;
    }

    using var lease = leaseFeature.Lease();
    var canvas = lease.SkCanvas;
    // Draw terminal grid onto canvas; lease.CurrentOpacity holds inherited visual opacity
}

```

3. **60 FPS `DispatcherTimer` Lifecycle:** Start the `DispatcherTimer` (`TimeSpan.FromSeconds(1.0 / 60.0)`) in `OnAttachedToVisualTree`, stop and unhook it in `OnDetachedFromVisualTree`, and gate `InvalidateVisual()` behind an `Interlocked` or volatile `_isDirty` flag so idle terminals do not trigger redundant Skia passes.

* **References:**
* [Custom control library | Avalonia Docs](https://docs.avaloniaui.net/docs/custom-controls/custom-control-library)
* [Custom rendering (`ICustomDrawOperation` & `ISkiaSharpApiLeaseFeature`) | Avalonia Docs](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering)
* [NuGet Gallery: `Avalonia.Skia` 12.1.6](https://www.nuget.org/packages/Avalonia.Skia/12.1.6)
* [Avalonia MSBuild Targets (`AvaloniaBuildTasks.targets`)](https://github.com/AvaloniaUI/Avalonia/blob/master/packages/Avalonia/AvaloniaBuildTasks.targets)



---

## 2. Supporting Both `net8.0` and `net10.0` with Avalonia 12.1.6

Avalonia `12.1.6` explicitly publishes native `net8.0` and `net10.0` target framework groups across `Avalonia`, `Avalonia.Skia`, `Avalonia.Desktop`, and `Avalonia.Headless.XUnit`. Per Avalonia's supported platform matrix, desktop targets (Windows, macOS, Linux) support `.NET 8.0` (LTS) and `.NET 10.0` (LTS), whereas iOS and Android require `.NET 10.0`.

### Multi-Targeting Strategy

Configure `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>` in both `XtermSharp.Net.csproj` and `XtermSharp.Net.Avalonia.csproj`:

* **Why multi-target instead of `net8.0` alone?** Shipping both `lib/net8.0/` and `lib/net10.0/` inside the `.nupkg` lets `net8.0` LTS apps consume the package without upgrading runtimes, while `net10.0` consumers automatically resolve the `net10.0` assembly and benefit from newer BCL intrinsics (`SearchValues<T>` for ANSI escape scanning, `System.Threading.Lock`, and zero-allocation `Span<T>` overloads) guarded with `#if NET10_0_OR_GREATER`.
* **C# Language Version:** Set `<LangVersion>latest</LangVersion>` in `Directory.Build.props`. Modern compiler-only features (collection expressions, primary constructors, `field` keyword) compile down to IL compatible with `net8.0`, while runtime-dependent features (`allows ref struct` generics) stay isolated inside `#if NET9_0_OR_GREATER` blocks.
* **Native Skia Assets:** `Avalonia.Skia` `12.1.6` declares `SkiaSharp (>= 3.119.4)` and `SkiaSharp.NativeAssets.Linux (>= 3.119.4)` for both `net8.0` and `net10.0`. If a consumer targets a specific RID on Windows or macOS, `SkiaSharp` automatically supplies `win-x64`, `win-arm64`, `osx-x64`, and `osx-arm64` native binaries.
* **References:**
* [Supported platforms (.NET version requirements) | Avalonia Docs](https://docs.avaloniaui.net/docs/supported-platforms)
* [NuGet Gallery: `Avalonia` 12.1.6](https://packages.nuget.org/packages/Avalonia/12.1.6)
* [NuGet Gallery: `Avalonia.Desktop` 12.1.6](https://www.nuget.org/packages/Avalonia.Desktop/12.1.6)



---

## 3. Headless Testing the Skia Terminal Control (`Avalonia.Headless.XUnit`)

`Avalonia.Headless.XUnit` `12.1.6` runs full layout, input, dispatcher, and rendering pipelines in memory on Linux, Windows, and macOS CI runners without Xvfb or a physical display.

### Test Project Setup (`XtermSharp.Net.Avalonia.Tests.csproj`)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>
    <IsPackable>false</IsPackable>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Avalonia.Headless.XUnit" Version="12.1.6" />
    <PackageReference Include="Avalonia.Skia" Version="12.1.6" />
    <PackageReference Include="Avalonia.Themes.Fluent" Version="12.1.6" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.12.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\XtermSharp.Net.Avalonia\XtermSharp.Net.Avalonia.csproj" />
  </ItemGroup>
</Project>

```

*(Note: Official `Avalonia.Headless.XUnit` `12.1.6` targets xUnit v2 (`2.9.x`). If you standardize on xUnit v3 across your solution, use `ProTest.Avalonia.Headless.XUnit.v3` instead.)*

### Enabling Real Skia Pixel Rendering in Headless Tests

By default, `.UseHeadless(new AvaloniaHeadlessPlatformOptions())` enables `UseHeadlessDrawing = true`, which uses a no-op stub renderer that produces zero pixels and returns `null` from `context.TryGetFeature<ISkiaSharpApiLeaseFeature>()`. To execute your `SKCanvas` rendering code and capture rendered frames in tests, explicitly enable `.UseSkia()` and set `UseHeadlessDrawing = false`:

```csharp
using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

public sealed class TestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }
}

public sealed class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions
        {
            UseHeadlessDrawing = false
        });
}

```

### Testing VT100 Output, 60 FPS Timer Ticks, and Frame Pixels

Use `[AvaloniaFact]` (which automatically marshals test execution onto Avalonia's UI thread and isolates `Application` state per test) combined with `Dispatcher.UIThread.RunJobs()`, `AvaloniaHeadlessPlatform.ForceRenderTimerTick()`, and `window.CaptureRenderedFrame()`:

```csharp
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using XtermSharp.Net.Avalonia;
using Xunit;

public sealed class TerminalControlHeadlessTests
{
    [AvaloniaFact]
    public void Renders_Colored_Ansi_Cells_To_Skia_Frame()
    {
        var terminal = new TerminalControl
        {
            Width = 640,
            Height = 384
        };

        var window = new Window
        {
            Width = 640,
            Height = 384,
            Content = terminal
        };

        window.Show();

        // Feed red background + bright green text escape sequence
        terminal.Feed("\x1b[41;92mOK\x1b[0m");

        // Flush queued dispatcher jobs and advance the render/60fps timer deterministically
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        // CaptureRenderedFrame() returns an Avalonia WriteableBitmap backed by Skia pixels
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(640, frame.PixelSize.Width);
    }
}

```

* **References:**
* [Headless Testing with XUnit | Avalonia Docs](https://docs.avaloniaui.net/docs/testing/headless-xunit)
* [Setting up the Headless Platform (`UseHeadlessDrawing` & `CaptureRenderedFrame`) | Avalonia Docs](https://docs.avaloniaui.net/docs/testing/setting-up-the-headless-platform)
* [NuGet Gallery: `Avalonia.Headless.XUnit` 12.1.6](https://packages.nuget.org/packages/Avalonia.Headless.XUnit/12.1.6)



---

## 4. Naming & Repository Structure Conventions (SSH.NET Style)

Modern .NET infrastructure libraries like `SSH.NET` (`sshnet/SSH.NET`) separate protocol/state-machine engines from UI frameworks, use Central Package Management (`Directory.Packages.props`), and embed deterministic SourceLink metadata into `.nupkg` artifacts.

### Recommended Repository Layout (`[github.com/sokol-44/XtermSharp.Net](https://github.com/sokol-44/XtermSharp.Net)`)

```text
XtermSharp.Net/
├── .github/
│   └── workflows/
│       └── ci-publish.yml
├── src/
│   ├── XtermSharp.Net/                        # Pure .NET VT100/xterm parser & buffer (zero UI deps)
│   │   ├── XtermSharp.Net.csproj
│   │   └── README.md
│   └── XtermSharp.Net.Avalonia/               # SkiaSharp Avalonia TerminalControl adapter
│       ├── Assets/
│       ├── Controls/
│       │   └── TerminalControl.cs
│       ├── Rendering/
│       │   └── TerminalDrawOperation.cs
│       ├── Themes/
│       │   └── TerminalControl.axaml
│       ├── Properties/
│       │   └── AssemblyInfo.cs
│       ├── XtermSharp.Net.Avalonia.csproj
│       └── README.md
├── tests/
│   ├── XtermSharp.Net.Tests/
│   │   └── XtermSharp.Net.Tests.csproj
│   └── XtermSharp.Net.Avalonia.Tests/
│       └── XtermSharp.Net.Avalonia.Tests.csproj
├── samples/
│   └── XtermSharp.Net.Avalonia.Demo/          # Desktop host with Avalonia.Desktop (IsPackable=false)
│       └── XtermSharp.Net.Avalonia.Demo.csproj
├── Directory.Build.props
├── Directory.Packages.props
├── LICENSE
└── XtermSharp.Net.sln

```

### Shared NuGet & SourceLink Metadata (`Directory.Build.props`)

Centralizing package metadata in `Directory.Build.props` ensures `XtermSharp.Net` and `XtermSharp.Net.Avalonia` share identical versioning, symbols, and SourceLink settings:

```xml
<Project>
  <PropertyGroup>
    <Authors>Michał Sokołowski</Authors>
    <Company>sokol-44</Company>
    <Copyright>Copyright (c) 2026 Michał Sokołowski</Copyright>
    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    <PackageProjectUrl>https://github.com/sokol-44/XtermSharp.Net</PackageProjectUrl>
    <RepositoryUrl>https://github.com/sokol-44/XtermSharp.Net.git</RepositoryUrl>
    <RepositoryType>git</RepositoryType>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <PackageTags>avalonia;terminal;xterm;vt100;pty;ssh;skiasharp;console</PackageTags>

    <!-- Deterministic builds & SourceLink debugging (.snupkg) -->
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>
    <ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true'">true</ContinuousIntegrationBuild>
  </PropertyGroup>

  <ItemGroup Condition="'$(IsPackable)' == 'true'">
    <None Include="README.md" Pack="true" PackagePath="\" />
  </ItemGroup>
</Project>

```

### Consumer Experience Parity with `SSH.NET`

With this split, a downstream desktop app (such as `LightSshClient`) consumes both libraries cleanly via standard NuGet references:

```xml
<ItemGroup>
  <PackageReference Include="SSH.NET" Version="2026.0.1" />
  <PackageReference Include="XtermSharp.Net.Avalonia" Version="1.0.0" />
</ItemGroup>

```

Installing `XtermSharp.Net.Avalonia` transitively brings in `XtermSharp.Net`, `Avalonia`, `Avalonia.Skia`, and `SkiaSharp` without forcing any specific desktop windowing package or theme onto the host application.

* **References:**
* [GitHub: `sshnet/SSH.NET` NuGet Package](https://github.com/sshnet/SSH.NET/pkgs/nuget/SSH.NET)
* [NuGet Gallery: `SSH.NET` 2026.0.0](https://www.nuget.org/packages/SSH.NET/2026.0.0)
* [NuGet Gallery: `Avalonia.Skia` 12.1.6](https://www.nuget.org/packages/Avalonia.Skia/12.1.6)
