# 01 — Core Contracts, Domain Models & Storage Schemas

All types in this document belong to `LightSshClient.Core` (`<TargetFramework>net10.0</TargetFramework>`, `<Nullable>enable</Nullable>`). Do not add external NuGet dependencies to this project.

---

## 1. Domain Models (`src/LightSshClient.Core/Models/`)

### `SessionProfile.cs`
Represents a saved or ad-hoc SSH connection profile. Never store plaintext or encrypted passwords in this model.

```csharp
namespace LightSshClient.Core.Models;

public sealed record SessionProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = string.Empty;
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = 22;
    public string Username { get; init; } = string.Empty;
    public string? PrivateKeyPath { get; init; }
    public string FontFamily { get; init; } = "Cascadia Mono, Consolas, Monospace";
    public double FontSize { get; init; } = 14.0;
    public int ScrollbackLines { get; init; } = 5000;
    public DateTimeOffset LastUsedUtc { get; init; } = DateTimeOffset.UtcNow;
}

```

### `HostFingerprint.cs`

Represents a server public key entry for Trust-On-First-Use (TOFU) verification.

```csharp
namespace LightSshClient.Core.Models;

public sealed record HostFingerprint(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    DateTimeOffset TrustedAtUtc);

```

### `HostKeyVerificationRequest.cs` & `HostKeyVerificationResult.cs`

Used to prompt the user when connecting to an unknown host or when a host key changes (MITM warning).

```csharp
namespace LightSshClient.Core.Models;

public sealed record HostKeyVerificationRequest(
    string Host,
    int Port,
    string KeyAlgorithm,
    string Sha256Fingerprint,
    bool IsKeyMismatch,
    string? PreviousFingerprint);

public enum HostKeyDecision
{
    Reject,
    AcceptOnce,
    AcceptAndSave
}

```

---

## 2. Core Interfaces (`src/LightSshClient.Core/Interfaces/`)

### `ISshSession.cs`

Contract implemented by `LightSshClient.Ssh.SshNetSession` and consumed by `LightSshClient.Terminal` and `LightSshClient.Desktop`.

```csharp
namespace LightSshClient.Core.Interfaces;

using LightSshClient.Core.Models;

public interface ISshSession : IAsyncDisposable
{
    bool IsConnected { get; }

    /// <summary>
    /// Raised on a background thread when raw bytes arrive from the remote shell.
    /// Subscribers must consume or copy the memory synchronously before returning.
    /// </summary>
    event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <summary>
    /// Raised when the SSH transport closes cleanly or due to an error.
    /// </summary>
    event Action<string>? Disconnected;

    /// <summary>
    /// Callback invoked when user confirmation is needed for an unknown or changed host key.
    /// </summary>
    Func<HostKeyVerificationRequest, Task<HostKeyDecision>>? VerifyHostKeyCallback { get; set; }

    /// <summary>
    /// Callback invoked when interactive password or key passphrase input is required prior to shell allocation.
    /// </summary>
    Func<string, bool, Task<string?>>? PromptSecretCallback { get; set; }

    Task ConnectAsync(SessionProfile profile, uint initialColumns, uint initialRows, CancellationToken ct = default);
    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken ct = default);
    void ResizeTerminal(uint columns, uint rows, uint widthPx, uint heightPx);
}

```

### `ITerminalBridge.cs`

Connects `ISshSession` I/O to the `XtermSharp` terminal engine and notifies the UI layer of title or bell events.

```csharp
namespace LightSshClient.Core.Interfaces;

public interface ITerminalBridge : IDisposable
{
    event Action<string>? TitleChanged;
    event Action? BellRang;

    void Attach(ISshSession session);
    void SendUserInput(ReadOnlySpan<byte> utf8OrVtBytes);
    void NotifyViewportResized(uint columns, uint rows, uint widthPx, uint heightPx);
}

```

### `ISessionStorage.cs`

Handles persistence of `SessionProfile` items and `HostFingerprint` entries.

```csharp
namespace LightSshClient.Core.Interfaces;

using LightSshClient.Core.Models;

public interface ISessionStorage
{
    Task<IReadOnlyList<SessionProfile>> LoadProfilesAsync(CancellationToken ct = default);
    Task SaveProfilesAsync(IEnumerable<SessionProfile> profiles, CancellationToken ct = default);

    Task<IReadOnlyList<HostFingerprint>> LoadKnownHostsAsync(CancellationToken ct = default);
    Task SaveKnownHostAsync(HostFingerprint fingerprint, CancellationToken ct = default);
}

```

---

## 3. Persistence Specification (`JsonSessionStorage.cs`)

* **Base Directory:** `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LightSshClient")`
* **Files:**
* `sessions.json`: JSON array of `SessionProfile` objects serialized with `System.Text.Json` (`WriteIndented = true`, `JsonNamingPolicy.CamelCase`).
* `known_hosts.json`: JSON array of `HostFingerprint` objects serialized with the same `JsonSerializerOptions`.


* **Concurrency:** Use a `SemaphoreSlim(1, 1)` inside `JsonSessionStorage` and write atomically via a temporary file (`*.tmp` + `File.Move(..., overwrite: true)`) to prevent file corruption on abrupt exit.