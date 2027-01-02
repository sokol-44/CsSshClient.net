using CsSshClient.Core.CommandLine;
using CsSshClient.Core.Services;

namespace CsSshClient.Core.Tests;

/// <summary>Tests for diagnostics config and bundle.</summary>
public sealed class DiagnosticsConfigAndBundleTests
{
    /// <summary>Config Loader Prefers Repo Tools Dumps In Dev Context.</summary>
    [Fact]
    public void ConfigLoader_PrefersRepoToolsDumpsInDevContext()
    {
        var repo = FindRepoRoot();
        Assert.NotNull(repo);
        var resolved = DiagnosticsConfigLoader.Load(baseDirectory: AppContext.BaseDirectory);
        Assert.True(resolved.IsDevRepo);
        Assert.Equal(Path.Combine(repo!, "tools", ".dumps"), resolved.DumpDirectory);
        Assert.Equal(Path.Combine(repo!, "tools", ".dumps"), resolved.LogDirectory);
    }

    /// <summary>Config Loader Cli Override Wins.</summary>
    [Fact]
    public void ConfigLoader_CliOverrideWins()
    {
        var temp = Path.Combine(Path.GetTempPath(), "cssh-diagcfg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var resolved = DiagnosticsConfigLoader.Load(new DiagnosticsConfigOverrides(DumpDirectory: temp, CrashDumpMode: "managed+native", WatchdogTimeoutSeconds: 15));
            Assert.Equal(Path.GetFullPath(temp), resolved.DumpDirectory);
            Assert.Equal("managed+native", resolved.Config.CrashDumpMode);
            Assert.Equal(15, resolved.Config.WatchdogTimeoutSeconds);
            Assert.True(resolved.Config.ManagedDumpEnabled);
            Assert.True(resolved.Config.NativeDumpEnabled);
        }
        finally { try { Directory.Delete(temp, true); } catch { } }
    }

    /// <summary>Config Loader Reads Json Config With Omitted Optional Fields.</summary>
    [Fact]
    public void ConfigLoader_ReadsJsonConfigWithOmittedOptionalFields()
    {
        var root = Path.Combine(Path.GetTempPath(), "cssh-diagjson-" + Guid.NewGuid().ToString("N"));
        var appDir = Path.Combine(root, "app");
        var toolsDir = Path.Combine(root, "tools");
        Directory.CreateDirectory(appDir);
        Directory.CreateDirectory(toolsDir);
        try
        {
            var logDir = Path.Combine(root, "logs");
            var dumpDir = Path.Combine(root, "dumps");
            var configPath = Path.Combine(toolsDir, "tools-config.json");
            File.WriteAllText(Path.Combine(root, "CsSshClient.slnx"), "<Solution />");
            File.WriteAllText(
                configPath,
                $$"""
                {
                  "version": 1,
                  "diagnostics": {
                    "logDirectory": "{{logDir.Replace("\\", "\\\\")}}",
                    "dumpDirectory": "{{dumpDir.Replace("\\", "\\\\")}}",
                    "exportDefaultIncludeNativeDumps": true
                  }
                }
                """);

            var resolved = DiagnosticsConfigLoader.Load(baseDirectory: appDir);

            Assert.True(resolved.IsDevRepo);
            Assert.Equal(Path.GetFullPath(logDir), resolved.Config.LogDirectory);
            Assert.Equal(Path.GetFullPath(dumpDir), resolved.Config.DumpDirectory);
            Assert.True(resolved.Config.ExportDefaultIncludeNativeDumps);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
    }

    /// <summary>Retention Prunes Old Files Keeps Active.</summary>
    [Fact]
    public void Retention_PrunesOldFiles_KeepsActive()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cssh-ret-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var old = Path.Combine(dir, "dump-20000101-000000-1-1.txt");
            var keep = Path.Combine(dir, "dump-latest.txt");
            var fresh = Path.Combine(dir, "dump-20990101-000000-2-2.txt");
            File.WriteAllText(old, "old");
            File.WriteAllText(keep, "keep");
            File.WriteAllText(fresh, "fresh");
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-30));
            File.SetLastWriteTimeUtc(fresh, DateTime.UtcNow);

            var cfg = new DiagnosticsResolvedConfig(new DiagnosticsConfig { DumpTextMaxFiles = 10, DumpTextRetentionDays = 7 }.Normalized(), dir, dir, false, null, null, null);
            DiagnosticsRetention.PruneDumps(cfg, DateTimeOffset.UtcNow);

            Assert.False(File.Exists(old));
            Assert.True(File.Exists(keep));
            Assert.True(File.Exists(fresh));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>Bundle Export Creates Manifest And Sanitizes.</summary>
    [Fact]
    public void BundleExport_CreatesManifestAndSanitizes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cssh-bundle-" + Guid.NewGuid().ToString("N"));
        var dumpDir = Path.Combine(dir, "dumps");
        var logDir = Path.Combine(dir, "logs");
        Directory.CreateDirectory(dumpDir);
        Directory.CreateDirectory(logDir);
        try
        {
            File.WriteAllText(Path.Combine(dumpDir, "dump-1.txt"), "password=hunter2 token=abc user=https://alice:secret@example.test/x");
            File.WriteAllText(Path.Combine(logDir, "session.log"), "debug1: hello\npassword=secret");
            var outZip = Path.Combine(dir, "bundle.zip");
            var resolved = new DiagnosticsResolvedConfig(DiagnosticsConfig.Default, logDir, dumpDir, false, null, null, null);

            var result = DiagnosticBundleService.Export(outZip, new DiagnosticBundleService.ExportOptions
            {
                Diagnostics = resolved,
                DumpDirectory = dumpDir,
                LogDirectory = logDir,
                Sessions = new[] { new DiagnosticBundleService.SessionDiagnosticSnapshot(1, "alice@host", "connected", "host.example", "alice", 22, "publickey") },
                RuntimeStage = "test"
            });

            Assert.True(File.Exists(result.BundlePath));
            using var zip = System.IO.Compression.ZipFile.OpenRead(outZip);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("manifest.json", names);
            Assert.Contains("snapshot.json", names);
            Assert.Contains("ring-buffer-tail.log", names);
            Assert.Contains(names, n => n.StartsWith("logs/", StringComparison.Ordinal));
            Assert.Contains(names, n => n.StartsWith("dumps/", StringComparison.Ordinal));

            var dumpText = ReadEntry(zip, "dumps/dump-1.txt");
            Assert.DoesNotContain("hunter2", dumpText);
            Assert.DoesNotContain("secret@example.test", dumpText);
            Assert.Contains("<redacted>", dumpText);

            var manifest = ReadEntry(zip, "manifest.json");
            Assert.Contains("\"formatVersion\": 1", manifest);
            Assert.DoesNotContain("alice@host", ReadEntry(zip, "snapshot.json"));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>Command Line Parser Parses Dump Dir And Crash Mode.</summary>
    [Fact]
    public void CommandLineParser_ParsesDumpDirAndCrashMode()
    {
        var ok = CommandLineParser.TryParse(new[] { "--crash-dump=managed+native", "--dump-dir", "C:/tmp/d", "--watchdog-timeout=30" }, out var options, out var error);
        Assert.True(ok);
        Assert.Null(error);
        Assert.True(options.CrashDump);
        Assert.Equal("managed+native", options.CrashDumpMode);
        Assert.Equal("C:/tmp/d", options.DumpDir);
        Assert.Equal(30, options.WatchdogTimeout);
    }

    /// <summary>Readiness Reports Managed And Native State.</summary>
    [Fact]
    public void Readiness_ReportsManagedAndNativeState()
    {
        var cfg = new DiagnosticsConfig { CrashDumpMode = "managed+native", WatchdogTimeoutSeconds = 5 }.Normalized();
        var readiness = DiagnosticsReadiness.Evaluate(cfg);
        Assert.NotNull(readiness);
        var text = System.Text.Json.JsonSerializer.Serialize(readiness);
        Assert.Contains("managedDump", text);
        Assert.Contains("nativeDump", text);
        Assert.Contains("watchdog", text);
    }

    /// <summary>Dump And Exit Service Watchdog Trigger Sets Exit Code.</summary>
    [Fact]
    public void DumpAndExitService_WatchdogTrigger_SetsExitCode()
    {
        var prev = DumpAndExitService.LastExitCode;
        try
        {
            using var svc = new DumpAndExitService(() => "t");
            svc.Trigger("watchdog", DumpAndExitService.WatchdogExitCode);
            Assert.Equal(10, DumpAndExitService.LastExitCode);
        }
        finally
        {
            DumpAndExitService.LastExitCode = prev;
        }
    }

    /// <summary>Harness Watchdog And Crash Produce Dump Artifacts And Exit Codes.</summary>
    /// <returns>The result.</returns>
    [Fact]
    public async Task Harness_WatchdogAndCrash_ProduceDumpArtifactsAndExitCodes()
    {
        var repo = FindRepoRoot();
        Assert.NotNull(repo);
        var harness = Path.Combine(repo!, "tests", "CsSshClient.DiagnosticsHarness", "CsSshClient.DiagnosticsHarness.csproj");
        var dumpDir = Path.Combine(Path.GetTempPath(), "cssh-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dumpDir);
        try
        {
            var watchdog = await RunHarnessAsync(harness, "watchdog", dumpDir);
            Assert.Equal(10, watchdog.ExitCode);
            Assert.Contains(Directory.GetFiles(dumpDir, "dump-*.txt"), f => File.ReadAllText(f).Contains("reason=watchdog"));

            var crash = await RunHarnessAsync(harness, "crash", dumpDir);
            Assert.Equal(11, crash.ExitCode);
            Assert.Contains(Directory.GetFiles(dumpDir, "dump-*.txt"), f => File.ReadAllText(f).Contains("crash_type=System.Exception"));
        }
        finally
        {
            try { Directory.Delete(dumpDir, true); } catch { }
        }
    }

    /// <summary>Bundle Export Includes Config Snapshot Without Secrets.</summary>
    [Fact]
    public void BundleExport_IncludesConfigSnapshotWithoutSecrets()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cssh-diag-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var output = Path.Combine(dir, "bundle.zip");
            var result = DiagnosticBundleService.Export(output, new DiagnosticBundleService.ExportOptions
            {
                DumpDirectory = dir,
                LogDirectory = dir,
                Sessions = new[] { new DiagnosticBundleService.SessionDiagnosticSnapshot(1, "sess", "connected", "host.example", "alice", 22, "publickey") },
                Diagnostics = DiagnosticsConfigLoader.Load(new DiagnosticsConfigOverrides(DumpDirectory: dir, LogDirectory: dir)),
                RuntimeStage = "test"
            });

            using var zip = System.IO.Compression.ZipFile.OpenRead(result.BundlePath);
            var config = ReadEntry(zip, "config-snapshot.json");
            Assert.Contains("Sanitized config snapshot", config);
            Assert.Contains("CrashDumpMode", config, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("passwordsIncluded", config, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("passphrasesIncluded", config, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("privateKeysIncluded", config, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("host.example", config);
            Assert.DoesNotContain("alice", config);

            var manifest = ReadEntry(zip, "manifest.json");
            Assert.Contains("config-snapshot.json", manifest);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    private static async Task<(int ExitCode, string Output)> RunHarnessAsync(string harnessProject, string mode, string dumpDir)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("run");
        psi.ArgumentList.Add("--project");
        psi.ArgumentList.Add(harnessProject);
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add(mode);
        psi.ArgumentList.Add(dumpDir);
        using var p = System.Diagnostics.Process.Start(psi)!;
        var stdout = await p.StandardOutput.ReadToEndAsync();
        var stderr = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return (p.ExitCode, stdout + Environment.NewLine + stderr);
    }

    /// <summary>Read Entry.</summary>
    /// <param name="zip">The zip.</param>
    /// <param name="name">The name.</param>
    /// <returns>The result.</returns>
    private static string ReadEntry(System.IO.Compression.ZipArchive zip, string name)
    {
        using var s = zip.GetEntry(name)!.Open();
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    /// <summary>Find Repo Root.</summary>
    /// <returns>The result.</returns>
    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CsSshClient.slnx"))) return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }
}
