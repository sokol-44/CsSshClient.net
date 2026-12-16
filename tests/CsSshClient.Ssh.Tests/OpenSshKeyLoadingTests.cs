namespace CsSshClient.Ssh.Tests;

/// <summary>
/// Key-loading tests: OpenSSH passthrough, passphrase signaling, and native
/// PuTTY .ppk v3 support (SSH.NET 2026.0.1 parses .ppk v2/v3 incl. Argon2 itself -
/// no custom adapter needed).
/// Generates throwaway OpenSSH keys with ssh-keygen; skips gracefully when it
/// is absent. The .ppk vector was produced by WinSCP /keygen from an
/// unencrypted ed25519 key and is checked in as a test asset.
/// </summary>
public sealed class OpenSshKeyLoadingTests : IDisposable
{
    private static readonly string? SshKeygenPath = ResolveSshKeygen();
    private const string Passphrase = "test-pass-123";

    /// <summary>Resolves ssh-keygen (Windows OpenSSH path or PATH lookup) for cross-platform runs.</summary>
    private static string? ResolveSshKeygen()
    {
        const string windowsPath = @"C:\Windows\System32\OpenSSH\ssh-keygen.exe";
        if (File.Exists(windowsPath))
            return windowsPath;

        var name = OperatingSystem.IsWindows() ? "ssh-keygen.exe" : "ssh-keygen";
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "CsSshClient-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// An unencrypted OpenSSH ed25519 key loads directly through SSH.NET
    /// (docs/prompt/0.1.0/06 §2.A.1 Test 4: OpenSSH passthrough).
    /// </summary>
    [Fact]
    public void UnencryptedOpenSshKey_LoadsDirectly()
    {
        var keyPath = GenerateKey(passphrase: null);
        using var key = new Renci.SshNet.PrivateKeyFile(keyPath);

        Assert.Contains(key.HostKeyAlgorithms, algorithm => algorithm.Name == "ssh-ed25519");
    }

    /// <summary>An encrypted OpenSSH key loads with the correct passphrase.</summary>
    [Fact]
    public void EncryptedOpenSshKey_LoadsWithPassphrase()
    {
        var keyPath = GenerateKey(Passphrase);
        using var key = new Renci.SshNet.PrivateKeyFile(keyPath, Passphrase);

        Assert.Contains(key.HostKeyAlgorithms, algorithm => algorithm.Name == "ssh-ed25519");
    }

    /// <summary>An encrypted key without a passphrase raises the prompt-and-retry signal.</summary>
    [Fact]
    public void EncryptedOpenSshKey_WithoutPassphrase_ThrowsPassPhraseException()
    {
        var keyPath = GenerateKey(Passphrase);

        Assert.Throws<Renci.SshNet.Common.SshPassPhraseNullOrEmptyException>(
            () => new Renci.SshNet.PrivateKeyFile(keyPath));
    }

    /// <summary>
    /// A real WinSCP-generated .ppk v3 (Encryption: none) loads natively —
    /// proves .ppk support without a custom adapter.
    /// </summary>
    [Fact]
    public void PpkV3UnencryptedVector_LoadsNatively()
    {
        var vectorPath = Path.Combine(AppContext.BaseDirectory, "TestVectors", "ed25519-v3-unencrypted.ppk");
        using var key = new Renci.SshNet.PrivateKeyFile(vectorPath);

        Assert.Contains(key.HostKeyAlgorithms, algorithm => algorithm.Name == "ssh-ed25519");
    }

    /// <summary>
    /// Live-discovered (2026-11-22, rig test): loading an encrypted OpenSSH key with a
    /// WRONG passphrase throws plain SshException ("random check bytes ... do not match"),
    /// NOT CryptographicException. This regression test pins that contract, because
    /// SshNetSession's passphrase-retry filter depends on it.
    /// </summary>
    [Fact]
    public void EncryptedOpenSshKey_WrongPassphrase_ThrowsRetryableSshException()
    {
        var keyPath = GenerateKey(Passphrase);

        var ex = Assert.Throws<Renci.SshNet.Common.SshException>(
            () => new Renci.SshNet.PrivateKeyFile(keyPath, "definitely-wrong"));

        Assert.Contains("random check bytes", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(SshNetSession.IsWrongPassphrase(ex), "Retry filter must classify this as a wrong passphrase.");
    }

    /// <summary>
    /// The retry classifier must NOT treat unrelated SshExceptions (corrupt file,
    /// unsupported format) as wrong-passphrase — those must fail fast, not prompt.
    /// </summary>
    [Fact]
    public void UnrelatedSshException_IsNotClassifiedAsWrongPassphrase()
    {
        Assert.False(SshNetSession.IsWrongPassphrase(new Renci.SshNet.Common.SshException("Invalid data length.")));
        Assert.False(SshNetSession.IsWrongPassphrase(new Renci.SshNet.Common.SshException("The file format is not supported.")));
    }

    /// <summary>
    /// Generates an ed25519 key via ssh-keygen into the isolated temp directory.
    /// Skips the test (xUnit v3 dynamic skip) when ssh-keygen is unavailable.
    /// </summary>
    private string GenerateKey(string? passphrase)
    {
        Assert.SkipWhen(SshKeygenPath is null, "ssh-keygen is not installed.");

        Directory.CreateDirectory(_directory);
        var keyPath = Path.Combine(_directory, Guid.NewGuid().ToString("N"));

        // -q quiet, -N passphrase ("" = unencrypted), -f output file.
        var psi = new System.Diagnostics.ProcessStartInfo(SshKeygenPath!)
        {
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("-t");
        psi.ArgumentList.Add("ed25519");
        psi.ArgumentList.Add("-N");
        psi.ArgumentList.Add(passphrase ?? string.Empty);
        psi.ArgumentList.Add("-f");
        psi.ArgumentList.Add(keyPath);
        psi.ArgumentList.Add("-q");

        using var process = System.Diagnostics.Process.Start(psi)!;
        process.WaitForExit(TimeSpan.FromSeconds(30));
        Assert.True(process.HasExited && process.ExitCode == 0, "ssh-keygen failed to generate a test key.");

        return keyPath;
    }

    /// <summary>Deletes generated key material after each test.</summary>
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temp key files; must not fail the test run.
        }
    }
}