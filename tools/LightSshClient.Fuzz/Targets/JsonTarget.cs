using System.Text.Json;
using LightSshClient.Core.Services;

namespace LightSshClient.Fuzz.Targets;

/// <summary>
/// Fuzz target: <see cref="JsonSessionStorage"/> load path over raw file bytes
/// (sessions.json AND known_hosts.json shapes). Input is written to an isolated
/// temp file per run and loaded through the production async path. Contract
/// (0.1.0 corrupt-file recovery): malformed JSON surfaces as
/// <see cref="JsonException"/> — surfaced to the UI, never silent data loss —
/// so ONLY JsonException is expected; anything else (NullReference,
/// ArgumentOutOfRange from hostile field values, hangs) is a finding.
/// </summary>
internal static class JsonTarget
{
    // One isolated directory per process; files overwritten per iteration.
    // Never touches %APPDATA% (fuzz must not corrupt the user's real profiles).
    private static readonly string BaseDir =
        Path.Combine(Path.GetTempPath(), "lsc-fuzz-json-" + Environment.ProcessId);
    private static readonly JsonSessionStorage Storage = new(BaseDir);

    /// <summary>Loads one hostile JSON document through both storage files.</summary>
    /// <param name="data">Raw file content (any bytes).</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        Directory.CreateDirectory(BaseDir);
        var bytes = data.ToArray();

        // Same bytes through both record shapes: SessionProfile (init-only
        // properties, lists) and HostFingerprint (positional record, dates).
        File.WriteAllBytes(Path.Combine(BaseDir, "sessions.json"), bytes);
        Load(() => Storage.LoadProfilesAsync().GetAwaiter().GetResult());

        File.WriteAllBytes(Path.Combine(BaseDir, "known_hosts.json"), bytes);
        Load(() => Storage.LoadKnownHostsAsync().GetAwaiter().GetResult());

        // 0.1.26 T4: round-trip the same bytes through the export/import seam
        // (sessions.json shape). Import returns [] on parse failure and must
        // never throw — an escaping exception is a finding.
        var exportPath = Path.Combine(BaseDir, "exported-sessions.json");
        File.WriteAllBytes(exportPath, bytes);
        _ = SessionExportService.Import(exportPath);
    }

    /// <summary>Runs one load, tolerating ONLY the documented JsonException.</summary>
    /// <param name="load">Production load call.</param>
    private static void Load(Func<object> load)
    {
        try
        {
            _ = load();
        }
        catch (JsonException)
        {
            // Expected: corrupt-file contract surfaces JsonException to the UI
            // (QuickConnectViewModel catches it); not a finding.
        }
    }
}
