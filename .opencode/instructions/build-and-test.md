# Build & Test Rules

- The solution is **`LightSshClient.slnx`**, not `.sln`; commands using `.sln` will fail.
- Build: `dotnet build LightSshClient.slnx -c Debug`
- All tests: `dotnet test LightSshClient.slnx --no-build` (`--no-build` requires the build step first).
- One test project: `dotnet test tests/LightSshClient.Terminal.Tests/LightSshClient.Terminal.Tests.csproj`
- One test: append `--filter FullyQualifiedName~KeyMapper`
- Toolchain: .NET 10 SDK, `net10.0`, and `TreatWarningsAsErrors=true` from `Directory.Build.props`; keep the build warning-free.
- Tests use xUnit v3 `3.2.2`, not 4.x: `Avalonia.Headless.XUnit 12.1.6` throws `MissingMethodException` against xUnit 4. Test projects must keep `<OutputType>Exe</OutputType>` for xUnit v3.
- No CI, linter, formatter, or codegen config exists. Build + tests are the only verification gates.
- PuTTY lives at `C:\Program Files\Internet\PuTTY`. `puttygen.exe --version` opens the GUI and hangs the shell; never use it as a CLI version check.
