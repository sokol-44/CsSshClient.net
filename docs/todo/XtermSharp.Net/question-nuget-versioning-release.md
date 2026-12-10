# question-nuget-versioning-release.md

Deeper research file — copy into Gemini AI for web research.

### Question

The standalone library `XtermSharp.Net` should ship versions following SemVer with a first
release `0.1.0`, then minors/majors, and be consumed by the parent app via pinned NuGet
versions.

Generate a deep research answer covering:
1. Best-practice versioning setup for .NET libraries: SemVer 2.0, tag-driven versioning
   (e.g. Nerdbank.GitVersioning / MinVer), pre-release conventions (`0.1.0-alpha.N`,
   `0.1.0-beta.N`).
2. How the release/tag flow should map library versions to parent app versions
   (parent currently at `0.2.0` in development after explicit user decision).
3. How to handle first release without a validation baseline (`PackageValidationBaselineVersion`)
   vs later releases, and when to cut `1.0.0`.
4. NuGet package metadata that should differ between `XtermSharp.Net` and `XtermSharp.Net.Avalonia`.

### Answer

## 1. Best-Practice Versioning Setup for .NET Libraries

### SemVer 2.0.0 Rules for Pre-`1.0.0` (`0.y.z`)

Under the [Semantic Versioning 2.0.0 Specification](https://semver.org/), normal versions take the `MAJOR.MINOR.PATCH` format:

* **Initial development (`0.y.z`):** Major version zero signals that the public API is still evolving and breaking changes may occur. Starting at `0.1.0` and incrementing `MINOR` (`0.2.0`, `0.3.0`) for new features or breaking changes while incrementing `PATCH` (`0.1.1`) for backward-compatible bug fixes gives downstream consumers predictable expectations prior to `1.0.0`.
* **Pre-release identifiers (`-alpha.N`, `-beta.N`, `-rc.N`):** Appended via a hyphen and dot-separated ASCII alphanumeric/hyphen tokens. SemVer 2.0 compares numeric dot-separated tokens numerically and non-numeric tokens lexically in ASCII order, meaning `0.1.0-alpha.2` precedes `0.1.0-alpha.11`, which precedes `0.1.0-beta.1`, which precedes `0.1.0-rc.1`, which precedes the stable `0.1.0` release.
* **Build metadata (`+sha`):** Appended via `+` (for example, `0.1.0-alpha.4+g8f2c1a9`) and ignored when resolving version precedence.
* **Immutability:** Once a version is published to a NuGet feed, its package contents must never be overwritten; any fix requires a new version increment.

### Tag-Driven vs. Commit-Height Tooling (`MinVer` vs. `Nerdbank.GitVersioning`)

| Dimension | [MinVer](https://github.com/adamralph/minver) ([NuGet](https://www.nuget.org/packages/MinVer/)) | [Nerdbank.GitVersioning (NBGV)](https://github.com/dotnet/nerdbank.gitversioning) ([NuGet](https://www.nuget.org/profiles/Nerdbank)) |
| --- | --- | --- |
| **Source of Truth** | Git tags (`v0.1.0`, `v0.1.0-beta.1`) | Checked-in `version.json` + Git commit height |
| **Tagged Commit Output** | Exact tag version (`0.1.0` or `0.1.0-beta.1`) | Computed from `version.json` + `publicReleaseRefSpec` |
| **Untagged Commit Output** | Auto-increments patch + height (`0.1.1-alpha.0.5`) | Auto-increments height (`0.1.0-alpha.5+g1a2b3c4`) |
| **Clone Requirements** | Requires full Git tag history (`fetch-depth: 0` in CI) | Works without tags; relies on commit graph depth |
| **Best Fit** | Clean single-branch GitHub Flow where `git tag` triggers releases | Multi-branch servicing (`release/v0.1`) and strict commit-level traceability |

For `XtermSharp.Net`, **MinVer** provides the cleanest tag-driven workflow with zero external configuration files. Add it to `Directory.Build.props` at the repository root with `PrivateAssets="All"` so it does not leak as a NuGet dependency:

```xml
<Project>
  <PropertyGroup>
    <MinVerTagPrefix>v</MinVerTagPrefix>
    <MinVerMinimumMajorMinor>0.1</MinVerMinimumMajorMinor>
    <MinVerDefaultPreReleaseIdentifiers>alpha.0</MinVerDefaultPreReleaseIdentifiers>
    <MinVerAutoIncrement>minor</MinVerAutoIncrement>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="MinVer" Version="8.0.0" PrivateAssets="All" />
  </ItemGroup>
</Project>

```

* Setting `MinVerMinimumMajorMinor` to `0.1` guarantees that every build prior to your first release tag resolves to `0.1.0-alpha.0.{height}`.
* Setting `MinVerAutoIncrement` to `minor` ensures that after tagging `v0.1.0`, subsequent untagged commits default to `0.2.0-alpha.0.{height}` rather than `0.1.1-alpha.0.{height}`, aligning with pre-`1.0.0` minor-bump conventions.

### Pre-Release Promotion Lifecycle

1. **`0.1.0-alpha.N` (Internal / CI Validation):** Tagged on `main` (e.g., `v0.1.0-alpha.1`) or produced automatically by CI on merges to validate API shape and parser behavior.
2. **`0.1.0-beta.N` (Integration Testing):** Tagged (`v0.1.0-beta.1`) once core features for `0.1.0` are complete, allowing the parent application to consume and test the package end-to-end.
3. **`0.1.0-rc.N` (API Freeze):** Tagged (`v0.1.0-rc.1`) when public signatures are frozen and only regression fixes are permitted.
4. **`0.1.0` (Stable Milestone):** Tagged (`v0.1.0`) once verified in the parent application, producing a clean, non-prerelease `.nupkg`.

---

## 2. Mapping Library Releases to Parent App Versions (`0.2.0`)

`XtermSharp.Net` (starting at `0.1.0`) and the parent application (currently at `0.2.0` in development) should maintain **independent version numbers** because each governs a separate contract: `XtermSharp.Net` versions terminal emulation APIs, whereas the parent app versions user-facing application releases.

### Pinning Strategy in the Parent App

Use NuGet [Central Package Management (CPM)](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management) via `Directory.Packages.props` in the parent repository so all projects resolve a single explicit version:

```xml
<!-- ParentApp/Directory.Packages.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>

  <ItemGroup>
    <!-- Exact bracket pin prevents silent floating upgrades during restore -->
    <PackageVersion Include="XtermSharp.Net" Version="[0.1.0]" />
    <PackageVersion Include="XtermSharp.Net.Avalonia" Version="[0.1.0]" />
  </ItemGroup>
</Project>

```

Using exact bracket notation (`[0.1.0]`) alongside `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>` enforces deterministic restores in CI and prevents accidental drift until a dependency-bump commit updates the pin.

### Release & Tag Mapping Matrix

| Library Tag (`XtermSharp.Net`) | Published Artifact | Parent App State (`0.2.0` dev) | Parent App Pin & Release Action |
| --- | --- | --- | --- |
| Untracked commits on `main` | `0.1.0-alpha.0.{height}` (CI/local feed) | Feature branch testing | Optional local/feed override during terminal feature spikes |
| `v0.1.0-alpha.1` / `v0.1.0-beta.1` | `0.1.0-beta.1` (NuGet pre-release) | Active `0.2.0` development | Pin `[0.1.0-beta.1]` in parent `main` to validate UI and PTY integration |
| `v0.1.0` | `0.1.0` (Stable NuGet release) | `0.2.0` release preparation | Bump pin to `[0.1.0]` **before** tagging parent `v0.2.0` (never ship stable `0.2.0` on a pre-release library) |
| `v0.1.1` (Bug fix) | `0.1.1` (Backward-compatible patch) | `0.2.0` released | Bump pin to `[0.1.1]` and cut parent patch `v0.2.1` |
| `v0.2.0` (Breaking/feature minor) | `0.2.0` (New minor) | `0.3.0` development cycle | Adopt `[0.2.0]` in parent `0.3.0` branch with required call-site updates |

### End-to-End Tag Flow

1. **Cut Library Tag:** Push `v0.1.0` in `XtermSharp.Net`. GitHub Actions runs `dotnet test`, `dotnet pack -c Release`, and `dotnet nuget push` for both `XtermSharp.Net` and `XtermSharp.Net.Avalonia`.
2. **Verify Feed Availability:** Wait for NuGet indexing (or local/GitHub Packages feed availability).
3. **Update Parent App Pin:** Open a PR in the parent repository updating `Directory.Packages.props` from `[0.1.0-beta.N]` to `[0.1.0]` and regenerating `packages.lock.json`.
4. **Cut Parent Tag:** Once the parent app's integration test suite passes against `0.1.0`, tag `v0.2.0` in the parent repository.

---

## 3. Handling `PackageValidationBaselineVersion` on First Release vs. Later Releases & Cutting `1.0.0`

### First Release (`0.1.0`): Enable Package Validation Without a Baseline

Microsoft's [Baseline Package Validator](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator) (`PackageValidationBaselineVersion`) resolves the specified baseline `.nupkg` from NuGet during `dotnet pack` to run `ApiCompat` checks. On `0.1.0`, no prior version exists on NuGet, so setting `PackageValidationBaselineVersion` will fail the pack step.

However, you should **still enable `<EnablePackageValidation>true</EnablePackageValidation>` from `0.1.0` onward** without setting a baseline version. According to Microsoft's [NuGet Package Compatibility Rules](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/nuget-package-compatibility-rules), package validation without a baseline still enforces **multi-targeting consistency** (verifying that assemblies across Target Framework Monikers such as `net8.0` and `net10.0` expose compatible public API surfaces):

```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <EnablePackageValidation>true</EnablePackageValidation>
    <!-- Leave empty for 0.1.0; set to 0.1.0 immediately after 0.1.0 is published -->
    <PackageValidationBaselineVersion></PackageValidationBaselineVersion>
  </PropertyGroup>
</Project>

```

### Subsequent Releases (`0.1.1`, `0.2.0`, and Beyond)

* **Patch releases (`0.1.1`, `0.1.2`):** Immediately after `0.1.0` ships to NuGet, set `<PackageValidationBaselineVersion>0.1.0</PackageValidationBaselineVersion>`. `ApiCompat` will now fail `dotnet pack` if any public type, method signature, or supported TFM is accidentally removed or broken.
* **Breaking minor releases in `0.y.z` (`0.2.0`):** Because SemVer allows breaking changes in `0.y.z` minor bumps, you have two clean workflows when preparing `0.2.0`:
1. **Suppression-audited transition:** Keep `PackageValidationBaselineVersion` at `0.1.0` during development and run `dotnet pack /p:GenerateCompatibilitySuppressionFile=true` to generate `CompatibilitySuppressions.xml`. Every intentional breaking API change is explicitly recorded in code review. Once `0.2.0` is published, delete `CompatibilitySuppressions.xml` and update `PackageValidationBaselineVersion` to `0.2.0`.
2. **Pre-release baseline:** Once `0.2.0-beta.1` is published with the new API shape, point `PackageValidationBaselineVersion` to `0.2.0-beta.1` so `0.2.0-beta.2` and `0.2.0` remain locked against regressions.



### When to Cut `1.0.0`

Per [SemVer 2.0.0](https://semver.org/spec/v2.0.0-rc.2.html) and [Semantic Versioning guidance](https://semver.org/spec/v1.0.0.html), promote `XtermSharp.Net` from `0.y.z` to `1.0.0` when all four criteria are met:

1. **Core abstraction boundary is proven:** `XtermSharp.Net` cleanly encapsulates terminal state, VT/ANSI escape sequence parsing, and buffer/cell models with zero coupling to Avalonia or UI-toolkit primitives.
2. **Production stability in the parent app:** The parent application ships in production relying on the API without requiring frequent signature refactoring.
3. **Strict backward compatibility is sustainable:** You are ready to enforce `PackageValidationBaselineVersion` across all `1.x` releases without compatibility suppressions, reserving any breaking change strictly for `2.0.0`.
4. **Target frameworks and runtime contracts are settled:** Supported TFMs (e.g., `net8.0`, `net10.0`), nullable reference type annotations, and trimming/AOT attributes (`IsTrimmable`, `IsAotCompatible`) are finalized.

---

## 4. NuGet Package Metadata: `XtermSharp.Net` vs. `XtermSharp.Net.Avalonia`

Centralize shared repository metadata in `Directory.Build.props` (`Authors`, `Company`, `PackageLicenseExpression`, `RepositoryUrl`, `RepositoryType`, `PackageIcon`, `PublishRepositoryUrl`, `EmbedUntrackedSources`), and differentiate package-specific metadata in each `.csproj` per [Microsoft's NuGet MSBuild Targets reference](https://learn.microsoft.com/en-us/nuget/reference/msbuild-targets):

| MSBuild Property | `XtermSharp.Net` | `XtermSharp.Net.Avalonia` |
| --- | --- | --- |
| `PackageId` | `XtermSharp.Net` | `XtermSharp.Net.Avalonia` |
| `Title` | `XtermSharp.Net` | `XtermSharp.Net.Avalonia` |
| `Description` | Headless, UI-agnostic VT100/xterm terminal emulator, ANSI/CSI escape parser, and screen buffer engine for .NET. | Avalonia UI terminal emulator control, hardware-accelerated text renderer, and keyboard/pointer input adapter powered by `XtermSharp.Net`. |
| `PackageTags` | `terminal;xterm;vt100;ansi;console;pty;emulator;cli;shell` | `avalonia;avaloniaui;terminal;xterm;vt100;console;control;ui;emulator` |
| `PackageReadmeFile` | `README.md` (headless `Terminal` initialization, feeding PTY byte streams, reading screen buffer cells) | `README.md` (AXAML control registration, theming, font configuration, and PTY binding) |
| `PackageProjectUrl` | Repository root or core library documentation URL | Avalonia control documentation section / README anchor URL |
| `PackageReleaseNotes` | Parser, buffer, and core emulation release notes | UI control, rendering, theming, and Avalonia compatibility release notes |
| **Dependencies** | Zero UI dependencies (pure BCL / `System.Buffers` / `System.Memory`) | Project/package reference to `XtermSharp.Net` + `Avalonia` UI packages |

### Reference `.csproj` Configurations

```xml
<!-- src/XtermSharp.Net/XtermSharp.Net.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>
    <PackageId>XtermSharp.Net</PackageId>
    <Title>XtermSharp.Net</Title>
    <Description>Headless, UI-agnostic VT100/xterm terminal emulator, ANSI/CSI escape sequence parser, and screen buffer engine for .NET.</Description>
    <PackageTags>terminal;xterm;vt100;ansi;console;pty;emulator;cli;shell</PackageTags>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <IsTrimmable>true</IsTrimmable>
    <IsAotCompatible>true</IsAotCompatible>
  </PropertyGroup>

  <ItemGroup>
    <None Include="README.md" Pack="true" PackagePath="\" />
  </ItemGroup>
</Project>

```

```xml
<!-- src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0</TargetFrameworks>
    <PackageId>XtermSharp.Net.Avalonia</PackageId>
    <Title>XtermSharp.Net.Avalonia</Title>
    <Description>Avalonia UI terminal emulator control, glyph renderer, and keyboard/pointer input adapter powered by XtermSharp.Net.</Description>
    <PackageTags>avalonia;avaloniaui;terminal;xterm;vt100;console;control;ui;emulator</PackageTags>
    <PackageReadmeFile>README.md</PackageReadmeFile>
  </PropertyGroup>

  <ItemGroup>
    <None Include="README.md" Pack="true" PackagePath="\" />
    <ProjectReference Include="..\XtermSharp.Net\XtermSharp.Net.csproj" />
    <PackageReference Include="Avalonia" Version="11.2.0" />
  </ItemGroup>
</Project>

```

---

### Reference Links

* [Semantic Versioning 2.0.0 Specification](https://semver.org/)
* [MinVer GitHub Repository & Configuration Guide](https://github.com/adamralph/minver)
* [Nerdbank.GitVersioning GitHub Repository](https://github.com/dotnet/nerdbank.gitversioning)
* [Microsoft Learn: Baseline Package Validator (`PackageValidationBaselineVersion`)](https://learn.microsoft.com/en-us/dotnet/fundamentals/apicompat/package-validation/baseline-version-validator)
* [Microsoft Learn: NuGet Package Compatibility Rules](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/nuget-package-compatibility-rules)
* [Microsoft Learn: NuGet Pack and Restore as MSBuild Targets](https://learn.microsoft.com/en-us/nuget/reference/msbuild-targets)
* [Microsoft Learn: Central Package Management (`Directory.Packages.props`)](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management)

