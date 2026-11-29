# Future Development Propositions & Roadmap (v0.2.0+)

## 1. Cross-Platform Native Execution & Packaging (Linux / macOS)

* **Runtime Clarification:** Mono is obsolete for this project. Because the solution targets `<TargetFramework>net10.0</TargetFramework>` and uses Avalonia, it runs **natively** on Linux and macOS via the modern .NET CoreCLR runtime and Avalonia's native rendering backends (Skia/X11/Wayland/Cocoa).
* **Native Packaging Proposals:**
* **Linux:** Build automated pipelines for `AppImage`, Flatpak (Flathub), and `.deb`/`.rpm` packages.
* **macOS:** Publish Universal binaries (`osx-x64` and `osx-arm64` Apple Silicon) and provision a Homebrew Cask formula.
* **Trimming & NativeAOT:** Enable `<PublishTrimmed>true</PublishTrimmed>` and investigate NativeAOT compilation to minimize startup latency and binary footprint.

---

## 2. Expanded Fuzzing & Security Hardening

* **Memory & Buffer Hardening:**
* Audit all cryptographic buffer lifecycles to ensure strict adherence to `CryptographicOperations.ZeroMemory(...)`.
* Implement bounds checks and overflow defenses in custom stream parsers.

* **Static Analysis (SAST):** Integrate Roslyn security analyzers, Microsoft Security DevOps CLI, and CodeQL into the build pipeline alongside `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.

---

## 3. Potential Bug Finding & Code Quality

* **Nullability Audit:** Remove `#nullable disable` from `LightSshClient.Terminal` by refactoring the vendored `XtermSharp` engine files to fully comply with C# nullable reference types.
* **Concurrency & Deadlock Audits:** Continuously profile `_terminalLock` contention under high-throughput data streams (`cat`/`yes` stress tests) to ensure zero UI thread starvation.
* **Dependency Auditing:** Automate vulnerability scanning for `SSH.NET`, `Avalonia`, and transitive packages via `dotnet audit` and Dependabot.

---

## 4. Unit & Visual Testing Expansion

* **`LightSshClient.Core.Tests`:** Establish the missing unit test project for `LightSshClient.Core` (storage schema migration, configuration parsing, session profile validation).
* **Headless UI Testing:** Expand `tests/LightSshClient.Desktop.Tests` using `Avalonia.Headless.XUnit` to cover complex MVVM interactions, dialog prompts (TOFU, secret prompts), and tab lifecycle management.
* **Visual Regression Testing:** Implement automated snapshot/pixel-diff testing for `TerminalControl` SkiaSharp rendering against reference VT100 screen captures (e.g., verifying correct SGR color rendering and box-drawing alignments).

---

## 5. Code & Execution Optimization

* **Allocation Reduction:** Profile memory allocations in the hot path of `TerminalBridge` and `XtermSharp` feed loops to eliminate runtime heap allocations during high-speed data bursts.
* **Span/Memory Optimization:** Convert legacy array slicing operations to use `ReadOnlySpan<byte>` and `MemoryPool<byte>` where applicable.

---

## 6. Proposed Additional Areas

* **Accessibility (a11y):** Add screen-reader structural hooks or text-export capabilities for accessibility compliance in terminal output selection buffers.
* **Diagnostics Bundling:** Implement a "Export Diagnostic Bundle" command in the UI that zips safe non-secret logs, system specs, and error states for bug reporting.