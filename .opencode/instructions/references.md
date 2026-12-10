# External References (auto-loaded)

Full analysis: `docs/references.md`. Query upstream repos via DeepWiki MCP (`tools.deepwiki.*`).

**Tool usage directive (user, 2026-11-24):** before running an unfamiliar tool or
changing its flags, query DeepWiki MCP (`tools.deepwiki.ask_wiki_question` /
`read_wiki_structure`) for documented syntax; do NOT blindly poke with different
parameter combinations — saves tokens and avoids GUI/hang traps.

## Quick index

- .NET 10 SDK/runtime (`net10.0`), TreatWarningsAsErrors=true (Terminal overrides false for vendor noise).
- Avalonia 12.1.6 (UI/Skia/headless tests); pin xUnit v3 3.2.2 (headless throws on xUnit 4).
- SSH.NET 2026.0.1 (Ssh) — MIT, AOT, .NET 8+. Parses OpenSSH + PuTTY .ppk v2/v3. Strict KEX, rsa-sha2, PQC. `ShellStream` (PTY, ChangeWindowSize, keep-alive via BaseClient), `PrivateKeyFile`, auth methods, `ConnectionInfo.Encryptions` is IOrderedDictionary. DeepWiki: `sshnet/SSH.NET`.
- XtermSharp.Net 0.2.0 (NuGet `XtermSharp.Net` / `XtermSharp.Net.Avalonia`, MIT, `net8.0;net10.0`, repo `github.com/sokol-44/XtermSharp.Net`, DeepWiki `https://deepwiki.com/sokol-44/XtermSharp.Net`) replaces vendored Terminal/XtermEngine. Upstream origin `migueldeicaza/XtermSharp` @ `1bed529`. DeepWiki semantics ref: `xtermjs/xterm.js`.
- NStack.Core 0.12.0 (transitive dep of XtermSharp.Net).
- CommunityToolkit.Mvvm 8.4.2, Microsoft.Extensions.DependencyInjection 11.0.0 (Desktop).
- Microsoft.Extensions.Logging.Abstractions 8.0.3 (Ssh, pinned to SSH.NET's).
- xUnit v3 3.2.2 + runner 4.0.1 + Test.Sdk 18.12.0 + coverlet 10.1.1 + Avalonia.Headless.XUnit 12.1.6.
- SharpFuzz 2.2.0 + libFuzzer-dotnet v2025.05.02.0904 (dev-only, tools/, not in slnx). Engine is platform-selected (Linux `libfuzzer-dotnet-debian`, Windows `libfuzzer-dotnet-windows.exe`); wine is a dynamic fallback only. Terminal fuzz moved to XtermSharp.Net (0.2.0); parent fuzz targets cli/json/agent/sshconfig. DeepWiki: `Metalnem/sharpfuzz`.
- Wine: checked dynamically via `wine --version` (Linux rig: 10.0 Debian). Fallback launcher for Windows-only binaries (PerfView 4.0.2, Windows libFuzzer engine); otherwise explicit unsupported-on-Linux notice.
- DeepWiki dev-tool repos (verified indexed 2026-11-24; full table: `docs/references.md` §"DeepWiki MCP repo index", memory `mem:deepwiki_repos`): PerfView `microsoft/perfview`, gcdump/dump/trace/counters `dotnet/diagnostics`, SpeedScope `jlfwong/speedscope`, Roslynator `dotnet/roslynator` (GitHub `JosefPihrt/Roslynator` redirects; no DeepWiki index under old name), dotnet format `dotnet/format` (+ `dotnet/roslyn`), BenchmarkDotNet `dotnet/BenchmarkDotNet` (0.15.8 pinned, used 0.1.20; `BenchmarkDotNet.Jobs.RuntimeMoniker`, unsealed benchmark classes), just `casey/just` (planned 0.1.22), pandoc `jgm/pandoc` (format conversion, e.g. PerfView GCStats HTML -> Markdown). XtermSharp has NO DeepWiki index — vendored source is truth.
- PuTTY at `C:\Program Files\Internet\PuTTY` (manual testing, .ppk source of truth). `puttygen.exe --version` hangs — never CLI-check.
- OpenSSH sshd (LAN rig server for tools/RigProbe).

## Onboarding a new reference

Follow the checklist in `docs/references.md` §"Onboarding checklist for future references": inventory row + detail section + README/AGENTS updates + instruction index + build/test. Query DeepWiki/Context7/Microsoft Learn per the workflow section. Persist findings to Serena memory when available.


