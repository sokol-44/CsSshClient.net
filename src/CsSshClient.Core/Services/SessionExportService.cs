using System.IO;
using System.Text.Json;
using CsSshClient.Core.Models;

namespace CsSshClient.Core.Services;

/// <summary>
/// Export/import of non-secret session metadata (0.1.9). Reuses the existing
/// JSON schema (camelCase, atomic writes). Never exports key material or passphrases.
/// </summary>
public static class SessionExportService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Writes <paramref name="profiles"/> to <paramref name="path"/>.</summary>
    public static void Export(IEnumerable<SessionProfile> profiles, string path)
    {
        var doc = new { version = 1, sessions = profiles };
        var json = JsonSerializer.Serialize(doc, Options);
        File.WriteAllText(path, json);
    }

    /// <summary>Reads profiles from <paramref name="path"/>; returns empty on failure.</summary>
    public static IReadOnlyList<SessionProfile> Import(string path)
    {
        if (!File.Exists(path)) return [];
        try
        {
            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream);
            if (!doc.RootElement.TryGetProperty("sessions", out var sessions) || sessions.ValueKind != JsonValueKind.Array)
                return [];
            var list = new List<SessionProfile>();
            foreach (var el in sessions.EnumerateArray())
            {
                var p = JsonSerializer.Deserialize<SessionProfile>(el.GetRawText(), Options);
                if (p is not null) list.Add(p);
            }
            return list;
        }
        catch
        {
            return [];
        }
    }
}