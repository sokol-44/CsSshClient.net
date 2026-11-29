using LightSshClient.Core.Models;

namespace LightSshClient.Core.Interfaces;

public interface ISessionStorage
{
    Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default);
    Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default);

    Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default);
    Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default);
}
