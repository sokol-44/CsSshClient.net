# Build & Test

- The solution is **`CsSshClient.slnx`**, not `.sln`; commands using `.sln` will fail.
- Build: `dotnet build CsSshClient.slnx -c Debug`
- All tests: `dotnet test CsSshClient.slnx --no-build` (`--no-build` requires the build step first).
- One test project: `dotnet test tests/CsSshClient.Desktop.Tests/CsSshClient.Desktop.Tests.csproj`
- One test: append `--filter FullyQualifiedName~KeyMapper`
- Toolchain: .NET 10 SDK, `net10.0`, and `TreatWarningsAsErrors=true` from `Directory.Build.props`; keep the build warning-free.
- Tests use xUnit v3 `3.2.2`, not 4.x: `Avalonia.Headless.XUnit 12.1.6` throws `MissingMethodException` against xUnit 4. Test projects must keep `<OutputType>Exe</OutputType>` for xUnit v3.
- CI: `.github/workflows/ci.yml` runs on `master` push/PR (ubuntu+windows, Debug build+test, Linux `dotnet format --verify-no-changes`). Release: `.github/workflows/release.yml` builds debug self-contained win-x64/linux-x64 zips on `v*` tags and creates a GitHub Release (`--generate-notes`, SHA256SUMS). Scheduled vuln audit: `.github/workflows/vuln-audit.yml`. Local gates remain: build + tests (and format).
- `puttygen.exe --version` opens the GUI and hangs the shell; never use it as a CLI version check.
