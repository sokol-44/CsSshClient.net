using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CsSshClient.Core.Services;

/// <summary>
/// Builds a diagnostic zip bundle (0.2.6) from allowlisted/sanitized entries.
/// Secrets must be excluded by construction; text entries are re-sanitized on export.
/// </summary>
public static partial class DiagnosticBundleService
{
    /// <summary>Current diagnostic bundle manifest format version.</summary>
    public const int FormatVersion = 1;

    /// <summary>
    /// Options controlling diagnostic bundle export.
    /// </summary>
    public sealed record ExportOptions
    {
        /// <summary>Gets a value indicating whether native dump files may be included.</summary>
        public bool IncludeNativeDumps { get; init; }
        /// <summary>Gets the output directory for the exported bundle.</summary>
        public string? OutputDirectory { get; init; }
        /// <summary>Gets the dump directory to scan for dump artifacts.</summary>
        public string? DumpDirectory { get; init; }
        /// <summary>Gets the log directory to scan for log artifacts.</summary>
        public string? LogDirectory { get; init; }
        /// <summary>Gets the resolved diagnostics configuration snapshot source.</summary>
        public DiagnosticsResolvedConfig? Diagnostics { get; init; }
        /// <summary>Gets session metadata snapshots to include in the bundle.</summary>
        public IReadOnlyList<SessionDiagnosticSnapshot>? Sessions { get; init; }
        /// <summary>Gets the current runtime stage label.</summary>
        public string? RuntimeStage { get; init; }
        /// <summary>Gets the application version string to record in the manifest.</summary>
        public string? AppVersion { get; init; }
    }

    /// <summary>
    /// Sanitized session metadata snapshot included in a diagnostic bundle.
    /// </summary>
    /// <param name="Id">Session identifier.</param>
    /// <param name="Name">Session display name.</param>
    /// <param name="State">Session state label.</param>
    /// <param name="Host">Host name, if available.</param>
    /// <param name="Username">User name, if available.</param>
    /// <param name="Port">Port number, if available.</param>
    /// <param name="AuthMethod">Authentication method label, if available.</param>
    /// <param name="HostFingerprint">Host fingerprint, if available.</param>
    public sealed record SessionDiagnosticSnapshot(
        int Id,
        string Name,
        string State,
        string? Host = null,
        string? Username = null,
        int? Port = null,
        string? AuthMethod = null,
        string? HostFingerprint = null);

    /// <summary>
    /// Result of a diagnostic bundle export.
    /// </summary>
    /// <param name="BundlePath">Absolute path to the created bundle.</param>
    /// <param name="ManifestJson">Serialized manifest JSON.</param>
    public sealed record ExportResult(string BundlePath, string ManifestJson);

    /// <summary>Legacy/simple creator kept for compatibility.</summary>
    public static void Create(string path, IEnumerable<(string Name, string Content)> entries)
    {
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (var (name, content) in entries)
            {
                var entry = zip.CreateEntry(name);
                using var w = new StreamWriter(entry.Open());
                w.Write(content);
            }
        }

        DiagnosticsFileSecurity.TryRestrictToOwner(path, isDirectory: false);
    }

    /// <summary>
    /// Exports a diagnostic bundle zip with sanitized snapshot, config, logs, and optional dumps.
    /// </summary>
    /// <param name="outputPath">Destination bundle path.</param>
    /// <param name="options">Export options.</param>
    /// <returns>Export result containing bundle path and manifest JSON.</returns>
    public static ExportResult Export(string outputPath, ExportOptions options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)) ?? ".");
        var manifestEntries = new List<object>();
        var diag = options.Diagnostics;
        var dumpDir = options.DumpDirectory ?? diag?.DumpDirectory ?? DumpAndExitService.DefaultDumpDirectory();
        var logDir = options.LogDirectory ?? diag?.LogDirectory ?? dumpDir;

        using (var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create))
        {
            var snapshot = BuildSnapshot(diag, options);
            AddJsonEntry(zip, manifestEntries, "snapshot.json", snapshot);

            var configSnapshot = BuildConfigSnapshot(diag);
            AddJsonEntry(zip, manifestEntries, "config-snapshot.json", configSnapshot);

            var tail = string.Join(Environment.NewLine, DebugLog.Tail(diag?.Config.RingBufferLines ?? 1000));
            AddTextEntry(zip, manifestEntries, "ring-buffer-tail.log", SanitizeText(tail));

            AddLogs(zip, manifestEntries, logDir);
            AddDumps(zip, manifestEntries, dumpDir, options.IncludeNativeDumps);

            var manifest = new
            {
                formatVersion = FormatVersion,
                createdUtc = DateTimeOffset.UtcNow.ToString("O"),
                app = new
                {
                    version = options.AppVersion ?? typeof(DiagnosticBundleService).Assembly.GetName().Version?.ToString(),
                    rid = System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier,
                    os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                    framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                },
                diagnostics = diag is null ? null : new
                {
                    diag.Config.CrashDumpMode,
                    diag.Config.WatchdogTimeoutSeconds,
                    diag.Config.LogMaxFileBytes,
                    diag.Config.LogMaxFiles,
                    diag.Config.LogMaxTotalBytes,
                    diag.Config.LogRetentionDays,
                    diag.Config.DumpTextMaxFiles,
                    diag.Config.DumpTextRetentionDays,
                    diag.Config.NativeDumpMaxFiles,
                    diag.Config.NativeDumpRetentionDays,
                    diag.Config.RingBufferLines,
                    logDirectory = NormalizePathForManifest(logDir),
                    dumpDirectory = NormalizePathForManifest(dumpDir),
                },
                nativeDumpsIncluded = options.IncludeNativeDumps,
                warnings = options.IncludeNativeDumps
                    ? new[] { "Native dumps may contain secrets from process memory. Share only with trusted parties." }
                    : Array.Empty<string>(),
                entries = manifestEntries.ToArray(),
            };

            var manifestJson = JsonSerializer.Serialize(manifest, ManifestJsonOptions);
            AddTextEntry(zip, manifestEntries, "manifest.json", manifestJson, addToManifest: false);
        }

        DiagnosticsFileSecurity.TryRestrictToOwner(outputPath, isDirectory: false);
        var finalManifest = JsonSerializer.Serialize(new { formatVersion = FormatVersion, output = NormalizePathForManifest(outputPath), entries = manifestEntries }, ManifestJsonOptions);
        return new ExportResult(outputPath, finalManifest);
    }

    /// <summary>Builds the sanitized runtime/session snapshot included in the bundle.</summary>
    private static object BuildSnapshot(DiagnosticsResolvedConfig? diag, ExportOptions options)
    {
        return new
        {
            capturedUtc = DateTimeOffset.UtcNow.ToString("O"),
            pid = Environment.ProcessId,
            stage = options.RuntimeStage ?? "unknown",
            diagnostics = diag is null ? null : new
            {
                diag.IsDevRepo,
                contextConfig = NormalizePathForManifest(diag.ContextConfigPath),
                localConfig = NormalizePathForManifest(diag.LocalConfigPath),
                config = diag.Config,
                logDirectory = NormalizePathForManifest(diag.LogDirectory),
                dumpDirectory = NormalizePathForManifest(diag.DumpDirectory),
                readiness = DiagnosticsReadiness.Evaluate(diag.Config),
            },
            sessions = (options.Sessions ?? Array.Empty<SessionDiagnosticSnapshot>()).Select(s => new
            {
                s.Id,
                name = Anonymize(s.Name),
                state = SanitizeText(s.State),
                host = Anonymize(s.Host),
                username = Anonymize(s.Username),
                s.Port,
                s.AuthMethod,
                hostFingerprint = s.HostFingerprint, // fingerprint is not secret; useful
            }).ToArray(),
            logSink = LogFileSink.Current?.DescribeState(),
        };
    }

    /// <summary>Builds the sanitized diagnostics configuration snapshot.</summary>
    private static object BuildConfigSnapshot(DiagnosticsResolvedConfig? diag)
    {
        return new
        {
            capturedUtc = DateTimeOffset.UtcNow.ToString("O"),
            note = "Sanitized config snapshot. Secrets/passwords/passphrases/keys/tokens are excluded by policy; paths normalized.",
            diagnostics = diag is null ? null : new
            {
                contextConfigPath = NormalizePathForManifest(diag.ContextConfigPath),
                localConfigPath = NormalizePathForManifest(diag.LocalConfigPath),
                isDevRepo = diag.IsDevRepo,
                logDirectory = NormalizePathForManifest(diag.LogDirectory),
                dumpDirectory = NormalizePathForManifest(diag.DumpDirectory),
                effective = new
                {
                    diag.Config.LogDirectory,
                    diag.Config.DumpDirectory,
                    diag.Config.LogMaxFileBytes,
                    diag.Config.LogMaxFiles,
                    diag.Config.LogMaxTotalBytes,
                    diag.Config.LogRetentionDays,
                    diag.Config.DumpTextMaxFiles,
                    diag.Config.DumpTextRetentionDays,
                    diag.Config.NativeDumpMaxFiles,
                    diag.Config.NativeDumpRetentionDays,
                    diag.Config.RingBufferLines,
                    diag.Config.ExportDefaultIncludeNativeDumps,
                    diag.Config.WatchdogTimeoutSeconds,
                    diag.Config.CrashDumpMode,
                }
            },
            privacy = new
            {
                passwordsIncluded = false,
                passphrasesIncluded = false,
                privateKeysIncluded = false,
                agentMaterialIncluded = false,
                sshPayloadsIncluded = false,
                terminalBufferIncluded = false,
                hostUserIdentifiersAnonymized = true,
            }
        };
    }

    /// <summary>Adds sanitized log files from the log directory to the bundle.</summary>
    private static void AddLogs(ZipArchive zip, List<object> manifestEntries, string logDir)
    {
        if (string.IsNullOrWhiteSpace(logDir) || !Directory.Exists(logDir)) return;
        foreach (var file in Directory.GetFiles(logDir, "*.log").OrderByDescending(f => f).Take(20))
        {
            try
            {
                var text = SanitizeText(File.ReadAllText(file));
                AddTextEntry(zip, manifestEntries, "logs/" + Path.GetFileName(file), text);
            }
            catch (Exception ex)
            {
                manifestEntries.Add(new { path = "logs/" + Path.GetFileName(file), error = ex.GetType().Name });
            }
        }
    }

    /// <summary>Adds dump files from the dump directory to the bundle.</summary>
    private static void AddDumps(ZipArchive zip, List<object> manifestEntries, string dumpDir, bool includeNative)
    {
        if (string.IsNullOrWhiteSpace(dumpDir) || !Directory.Exists(dumpDir)) return;
        foreach (var file in Directory.GetFiles(dumpDir, "dump-*.txt").OrderByDescending(f => f).Take(20))
        {
            try { AddTextEntry(zip, manifestEntries, "dumps/" + Path.GetFileName(file), SanitizeText(File.ReadAllText(file))); }
            catch (Exception ex) { manifestEntries.Add(new { path = "dumps/" + Path.GetFileName(file), error = ex.GetType().Name }); }
        }

        if (!includeNative) return;
        foreach (var pattern in new[] { "*.dmp", "coredump*" })
        {
            foreach (var file in Directory.GetFiles(dumpDir, pattern).OrderByDescending(f => f).Take(5))
            {
                try { AddBinaryEntry(zip, manifestEntries, "dumps/native/" + Path.GetFileName(file), File.ReadAllBytes(file)); }
                catch (Exception ex) { manifestEntries.Add(new { path = "dumps/native/" + Path.GetFileName(file), error = ex.GetType().Name }); }
            }
        }
    }

    /// <summary>Adds a JSON entry to the zip and records its manifest metadata.</summary>
    private static void AddJsonEntry(ZipArchive zip, List<object> manifestEntries, string name, object value)
    {
        var json = JsonSerializer.Serialize(value, ManifestJsonOptions);
        AddTextEntry(zip, manifestEntries, name, SanitizeText(json));
    }

    /// <summary>Adds a UTF-8 text entry to the zip and optionally records manifest metadata.</summary>
    private static void AddTextEntry(ZipArchive zip, List<object> manifestEntries, string name, string content, bool addToManifest = true)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using (var stream = entry.Open())
            stream.Write(bytes, 0, bytes.Length);
        if (addToManifest)
            manifestEntries.Add(new { path = name, size = bytes.LongLength, sha256 = Sha256(bytes), utc = DateTimeOffset.UtcNow.ToString("O") }); // DevSkim: ignore DS197836 - hashes file bytes, not time value
    }

    /// <summary>Adds a binary entry to the zip and records its manifest metadata.</summary>
    private static void AddBinaryEntry(ZipArchive zip, List<object> manifestEntries, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using (var stream = entry.Open())
            stream.Write(bytes, 0, bytes.Length);
        manifestEntries.Add(new { path = name, size = bytes.LongLength, sha256 = Sha256(bytes), utc = DateTimeOffset.UtcNow.ToString("O"), native = true }); // DevSkim: ignore DS197836 - hashes file bytes, not time value
    }

    /// <summary>Computes a lowercase hex SHA-256 hash for manifest integrity metadata.</summary>
    private static string Sha256(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Sanitizes diagnostic text by redacting sensitive values line-by-line.</summary>
    internal static string SanitizeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        // Reuse existing dump redaction patterns by piggybacking on a simple line-based scrub.
        // Keep this conservative: redact obvious secrets/tokens.
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
            lines[i] = RedactLine(lines[i]);
        return string.Join(Environment.NewLine, lines);
    }

    private const int RedactionRegexTimeoutMs = 500;
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    [GeneratedRegex(@"(https?://)([^@\s/]+)@", RegexOptions.CultureInvariant, RedactionRegexTimeoutMs)]
    private static partial Regex UrlUserInfoRegex();

    /// <summary>Redacts sensitive tokens from a single diagnostic text line.</summary>
    private static string RedactLine(string line)
    {
        if (string.IsNullOrEmpty(line)) return line;
        // Redact common key/value secrets.
        foreach (var marker in new[] { "password=", "passphrase=", "token=", "secret=", "PASSWORD=", "TOKEN=", "SECRET=" })
        {
            var idx = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var end = idx + marker.Length;
                while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] != ',' && line[end] != ';') end++;
                line = $"{line.AsSpan(0, idx + marker.Length)}<redacted>{line.AsSpan(end)}";
            }
        }
        // Redact user:pass@ in URLs
        line = UrlUserInfoRegex().Replace(line, "$1<redacted>@");
        // Redact home paths
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
            line = line.Replace(home, "<USER_HOME>", StringComparison.OrdinalIgnoreCase);
        var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(lad))
            line = line.Replace(lad, "%LOCALAPPDATA%", StringComparison.OrdinalIgnoreCase);
        return line;
    }

    /// <summary>Returns a stable anonymized label for a sensitive value.</summary>
    internal static string Anonymize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        // Keep a stable short hash for correlation, not the raw value.
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return "anon-" + Convert.ToHexString(bytes, 0, 6).ToLowerInvariant();
    }

    /// <summary>Normalizes a path for manifest output without exposing unnecessary local detail.</summary>
    private static string? NormalizePathForManifest(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        var p = path;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
            p = p.Replace(home, "<USER_HOME>", StringComparison.OrdinalIgnoreCase);
        var lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(lad))
            p = p.Replace(lad, "%LOCALAPPDATA%", StringComparison.OrdinalIgnoreCase);
        return p;
    }
}
