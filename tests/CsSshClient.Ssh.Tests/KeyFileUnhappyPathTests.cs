using CsSshClient.Core.Models;
using Renci.SshNet.Common;

namespace CsSshClient.Ssh.Tests;

/// <summary>
/// 0.1.1 T3: unhappy paths for key loading and the passphrase-retry loop.
/// Key loading happens in BuildConnectionInfo BEFORE any TCP connect, so these
/// tests run offline against an unreachable address. Timing bounds guard the
/// PuTTY 0.76/0.85 regression class (tight loop / overflow on hostile key files).
/// Governing spec: docs/prompt/0.1.0/02-ssh-and-ppk-spec.md.
/// </summary>
public sealed class KeyFileUnhappyPathTests : IDisposable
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

    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "ssh-unhappy-" + Guid.NewGuid().ToString("N"));

    /// <summary>Test-run cancellation token (xUnit1051).</summary>
    private static CancellationToken CT => TestContext.Current.CancellationToken;

    /// <summary>Removes generated key material.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException)
        { // Best-effort temp cleanup; must not fail the run.
        }
    }

    /// <summary>Writes raw content as a candidate key file and returns its path.</summary>
    private string WriteKey(string name, string content)
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Generates an ed25519 key (skips when ssh-keygen is unavailable).</summary>
    private string GenerateKey(string? passphrase)
    {
        Assert.SkipWhen(SshKeygenPath is null, "ssh-keygen is not installed.");
        Directory.CreateDirectory(_dir);
        var keyPath = Path.Combine(_dir, Guid.NewGuid().ToString("N"));
        var psi = new System.Diagnostics.ProcessStartInfo(SshKeygenPath!)
        {
            RedirectStandardError = true,
            UseShellExecute = false
        };
        psi.ArgumentList.Add("-t"); psi.ArgumentList.Add("ed25519");
        psi.ArgumentList.Add("-N"); psi.ArgumentList.Add(passphrase ?? string.Empty);
        psi.ArgumentList.Add("-f"); psi.ArgumentList.Add(keyPath);
        psi.ArgumentList.Add("-q");
        using var process = System.Diagnostics.Process.Start(psi)!;
        process.WaitForExit(TimeSpan.FromSeconds(30));
        Assert.True(process.HasExited && process.ExitCode == 0, "ssh-keygen failed.");
        return keyPath;
    }

    /// <summary>
    /// Runs ConnectAsync (key loading precedes TCP) with a hard 10 s watchdog —
    /// a hostile key file must fail fast, never tight-loop (PuTTY 0.76 class).
    /// Returns the thrown exception.
    /// </summary>
    private static async Task<Exception> ConnectExpectingKeyFailure(string keyPath, Func<string, bool, Task<string?>>? prompt)
    {
        await using var session = new SshNetSession { PromptSecretCallback = prompt };
        var profile = new SessionProfile { Host = "127.0.0.1", Port = 1, Username = "u", PrivateKeyPath = keyPath };
        var connect = session.ConnectAsync(profile, 80, 24, CT);
        var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(10), CT));
        Assert.True(done == connect, "Key loading hung (>10 s) on a hostile key file.");
        return await Assert.ThrowsAnyAsync<Exception>(() => connect);
    }

    /// <summary>Unhappy: garbage bytes are rejected fast with zero passphrase prompts.</summary>
    [Fact]
    public async Task GarbageKeyFile_FailsFast_NoPrompts()
    {
        var path = WriteKey("garbage", "this is not a key at all, just prose\n" + new string('x', 4096));
        var prompts = 0;
        var ex = await ConnectExpectingKeyFailure(path, (_, _) => { prompts++; return Task.FromResult<string?>("pw"); });
        Assert.Equal(0, prompts); // corrupt format must not trigger the retry loop
        Assert.IsNotType<SshAuthenticationException>(ex);
    }

    /// <summary>Unhappy: zero-length key file rejected, no prompts, no hang.</summary>
    [Fact]
    public async Task EmptyKeyFile_FailsFast()
    {
        var path = WriteKey("empty", "");
        var prompts = 0;
        await ConnectExpectingKeyFailure(path, (_, _) => { prompts++; return Task.FromResult<string?>("pw"); });
        Assert.Equal(0, prompts);
    }

    /// <summary>Unhappy: truncated OpenSSH key (cut mid-base64) rejected without prompting.</summary>
    [Fact]
    public async Task TruncatedOpenSshKey_FailsFast()
    {
        var full = GenerateKey(null);
        var text = await File.ReadAllTextAsync(full, CT);
        var path = WriteKey("truncated-openssh", text[..(text.Length / 2)]);
        var prompts = 0;
        await ConnectExpectingKeyFailure(path, (_, _) => { prompts++; return Task.FromResult<string?>("pw"); });
        Assert.Equal(0, prompts);
    }

    /// <summary>Unhappy: truncated .ppk v3 (header only) rejected without prompting.</summary>
    [Fact]
    public async Task TruncatedPpk_FailsFast()
    {
        var path = WriteKey("truncated.ppk",
            "PuTTY-User-Key-File-3: ssh-ed25519\nEncryption: none\nComment: cut\n");
        var prompts = 0;
        await ConnectExpectingKeyFailure(path, (_, _) => { prompts++; return Task.FromResult<string?>("pw"); });
        Assert.Equal(0, prompts);
    }

    /// <summary>Unhappy: .ppk with corrupted key body (bad MAC/base64) fails, not retryable as wrong passphrase.</summary>
    [Fact]
    public async Task CorruptPpkBody_FailsFast()
    {
        var vector = Path.Combine(AppContext.BaseDirectory, "TestVectors", "ed25519-v3-unencrypted.ppk");
        var lines = (await File.ReadAllLinesAsync(vector, CT)).ToList();
        // Corrupt the private-key base64 payload (line after "Private-Lines:").
        var idx = lines.FindIndex(l => l.StartsWith("Private-Lines:", StringComparison.Ordinal));
        lines[idx + 1] = new string('A', lines[idx + 1].Length);
        var path = WriteKey("corrupt.ppk", string.Join("\n", lines));
        await ConnectExpectingKeyFailure(path, null);
    }

    /// <summary>Unhappy: wrong passphrase forever → bounded retries (3 attempts, 2 prompts), then throws.</summary>
    [Fact]
    public async Task WrongPassphraseForever_RetryBounded()
    {
        var path = GenerateKey(Passphrase);
        var prompts = 0;
        var ex = await ConnectExpectingKeyFailure(path, (_, isSecret) =>
        {
            prompts++;
            Assert.True(isSecret); // passphrase prompts must be masked
            return Task.FromResult<string?>("always-wrong");
        });
        Assert.Equal(2, prompts); // maxAttempts=3: initial + 2 retries
        Assert.IsType<SshException>(ex);
        Assert.True(SshNetSession.IsWrongPassphrase((SshException)ex));
    }

    /// <summary>Happy recovery: wrong then right passphrase succeeds past key loading (fails later at TCP, not at key).</summary>
    [Fact]
    public async Task WrongThenRightPassphrase_KeyLoads()
    {
        var path = GenerateKey(Passphrase);
        var prompts = 0;
        var ex = await ConnectExpectingKeyFailure(path, (_, _) =>
            Task.FromResult<string?>(++prompts == 1 ? "wrong" : Passphrase));
        Assert.Equal(2, prompts);
        // Key loaded on retry; the failure must now be transport-level, not passphrase.
        Assert.False(ex is SshException s && SshNetSession.IsWrongPassphrase(s));
        Assert.IsNotType<SshPassPhraseNullOrEmptyException>(ex);
    }

    /// <summary>Unhappy: user cancels the passphrase prompt → clean auth abort, no further prompts.</summary>
    [Fact]
    public async Task CancelledPassphrasePrompt_AbortsCleanly()
    {
        var path = GenerateKey(Passphrase);
        var prompts = 0;
        var ex = await ConnectExpectingKeyFailure(path, (_, _) => { prompts++; return Task.FromResult<string?>(null); });
        Assert.Equal(1, prompts);
        Assert.IsType<SshAuthenticationException>(ex);
    }

    /// <summary>Unhappy: nonexistent key path fails fast with no prompts.</summary>
    [Fact]
    public async Task MissingKeyFile_FailsFast()
    {
        var prompts = 0;
        await ConnectExpectingKeyFailure(Path.Combine(_dir, "does-not-exist"), (_, _) => { prompts++; return Task.FromResult<string?>("pw"); });
        Assert.Equal(0, prompts);
    }

    /// <summary>Security: exception messages from hostile key files never contain the offered passphrase.</summary>
    [Fact]
    public async Task FailureMessages_DoNotLeakPassphrase()
    {
        var path = GenerateKey(Passphrase);
        const string offered = "unique-secret-marker-9001";
        var ex = await ConnectExpectingKeyFailure(path, (_, _) => Task.FromResult<string?>(offered));
        Assert.DoesNotContain(offered, ex.ToString());
    }
}
