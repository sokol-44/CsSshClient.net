## NuGet / install / consume path

The engine csproj (`src/XtermSharp.Net/src/XtermSharp.Net/XtermSharp.Net.csproj`) is package-ready (`PackageId=XtermSharp.Net`, `PackageReadmeFile=README.md`, LICENSE/NOTICE present) but **missing the 4 fields NuGet.org requires for acceptance**: `PackageLicenseExpression=MIT`, `PackageProjectUrl`, `RepositoryUrl`, `PackageVersion`. That's Task 11 (pending; needs a NuGet.org account + API key).

**1. Publish** (after adding those 4 fields):
```
dotnet pack src/XtermSharp.Net/src/XtermSharp.Net/XtermSharp.Net.csproj -c Release -o ./nuget
dotnet pack src/XtermSharp.Net/src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj -c Release -o ./nuget
dotnet nuget push ./nuget/XtermSharp.Net.*.nupkg -k <nuget-api-key> -s "https://api.nuget.org/v3/index.json"
```
API key from https://www.nuget.org/account/apikeys.

**2. Install** (in a consuming project):
```
dotnet add package XtermSharp.Net          # engine (UI-free)
dotnet add package XtermSharp.Net.Avalonia # Skia/Avalonia terminal control
```
Pin the version in `Directory.Packages.props` (central PM) to `0.2.0`.

**3. Consume in CsSshClient.net**: replace `src/CsSshClient.Terminal` with the two `PackageReference`s, rename namespaces from the old vendored names to `XtermSharp.Net`, and drop the local engine folder. Engine → `XtermSharp.Net`; the UI control → `XtermSharp.Net.Avalonia`.

One caveat: the engine depends on `NStack.Core 0.12.0` (transitive) and the Avalonia package on `Avalonia.Skia` — both already in the parent's Terminal project, so no new runtime deps beyond what's there.