using LightSshClient.Core.Models;

namespace LightSshClient.Core.Interfaces;

/// <summary>
/// Persistence port for session profiles and trusted host fingerprints
/// (hexagonal/ports-and-adapters pattern). Implemented by
/// <c>JsonSessionStorage</c> in Core; the SSH layer uses it to persist
/// TOFU host keys without knowing anything about the file format.
/// </summary>
public interface ISessionStorage
{
    /// <summary>Loads all saved profiles from <c>sessions.json</c>; empty when none exist.</summary>
    /// <param name="ct">Cancels the pending load.</param>
    Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default);

    /// <summary>Replaces the entire profile collection atomically.</summary>
    /// <param name="profiles">The full set of profiles to persist.</param>
    /// <param name="ct">Cancels the pending save.</param>
    Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default);

    /// <summary>Loads all trusted fingerprints from <c>known_hosts.json</c>; empty when none exist.</summary>
    /// <param name="ct">Cancels the pending load.</param>
    Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default);

    /// <summary>
    /// Upserts one trusted fingerprint, keyed by (host, port); an existing entry
    /// for the same endpoint is replaced. Used when the user accepts a host key.
    /// </summary>
    /// <param name="fingerprint">The newly trusted host key entry.</param>
    /// <param name="ct">Cancels the pending save.</param>
    Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default);
}
