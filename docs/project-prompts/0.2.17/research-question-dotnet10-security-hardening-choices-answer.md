.NET 10 Security-Hardening Design for CsSshClient.net 0.2.17For the CsSshClient.net 0.2.17 security-hardening pass (baseline verified December 23, 2026), keep every recorded architectural decision (Q1–Q9) intact while applying five targeted corrections supported by current evidence: (1) confirm that SSH.NET 2026.0.1 requires no emergency upgrade, because the SCP path traversal advisory CVE-2026-150233 (GHSA-h4g8-5qcx-7ccw, published December 15, 2026) affects < 2026.0.1 and is fixed in 2026.0.1; (2) dispose SshClient before ShellStream without calling Disconnect() first to avoid the open sshnet/SSH.NET#1851 AB-BA deadlock, and dispose caller-owned credentials sequentially inside the same teardown task; (3) pin gitleaks v8.30.1 (MIT) knowing it entered security-patches-only maintenance in 2026 while its author shifts focus to Betterleaks; (4) flag the repo's AllowOsc52Read=true default for explicit threat-model review as a potential clipboard-exfiltration surface; and (5) reconcile the threshold mismatch between restore-time NuGetAuditLevel=moderate (under TreatWarningsAsErrors=true) and tools/dev.ps1 audit (High/Critical).Two evidence limits constrain conclusions as of December 23, 2026. First, primary documentation was unavailable for OSV-Scanner v2 CLI flags and NuGet parser behavior, for Microsoft's complete .NET 10 AnalysisMode=Recommended per-rule default-severity matrix, and for the full thread/status of sshnet/SSH.NET#1840 and Avalonia 12.1.6 Windows/macOS BclLauncher.cs internals; local verification commands are specified instead of guessing undocumented flags or defaults. Second, pure managed .NET 10 cannot safely erase immutable System.String secrets, guarantee zero copies across GC/JIT/swap/crash dumps, or perform atomic openat2-style path confinement without native P/Invoke; those limits must be recorded as explicit residual risks rather than hidden behind brittle workarounds.1. Secret Zeroization in Managed .NET 10Official Guidance, JIT/GC Survival, and Buffer MechanicsMicrosoft's reference guidance for clearing owned secret buffers centers on CryptographicOperations.ZeroMemory(Span<byte>) (API docs view currently net-11.0), which exists specifically to future-proof against potential runtime or JIT optimizations that could eliminate memory-clearing writes, analogous to Windows SecureZeroMemory. As .NET runtime collaborator bartonjs explained in a 2021 discussion (dotnet/runtime#48697), current C#, F#, VB.NET, and JIT rules already forbid dropping writes such as Array.Clear() or Span<T>.Clear() in the way C compilers elide memset before free—so Array.Clear() works today except when a moving garbage collector relocates and copies an unpinned array before clearing executes. Using ZeroMemory provides the explicit contract that future optimizers cannot elide the wipe. For char[] buffers, MemoryMarshal.AsBytes(chars.AsSpan()) projects the buffer onto Span<byte> so the same ZeroMemory call clears it (no Span<char> overload appears in the consulted API overview).Pinning must span the entire lifetime during which a buffer holds secret material, not merely the clearing call. Allocating via GC.AllocateArray<byte>(length, pinned: true) places the array on the Pinned Object Heap (POH), preventing GC compaction copies and reducing Gen0 pinning fragmentation. Callers must populate that pinned buffer directly via destination-buffer APIs such as Encoding.UTF8.GetBytes(ReadOnlySpan<char>, Span<byte>), never allocating overloads like Encoding.UTF8.GetBytes(string) that allocate an unpinned array and silently overwrite the reference. Although a .NET 10 JIT overview blog notes that the runtime can stack-allocate small value-type arrays, that optimization cannot be relied on as a security pinning contract, and stack allocations (stackalloc, bounded strictly to small buffers to avoid stack overflow) still leave data in stack memory until overwritten by subsequent frames unless explicitly cleared before return. Potential CPU register spills during cryptographic or decoding routines are also unguarded from pure managed C#.SecureString, String Immutability, and Analyzer CoverageSecureString must not be adopted in 0.2.17. While not removed or confirmed as compiler-[Obsolete] in the cited .NET API pages (and noted on Microsoft Q&A as still not deprecated in legacy .NET Framework 4.8; .NET 5 introduced custom-diagnostic obsoletion mechanisms for selected APIs generally), Microsoft's DE0001 guidance and SecureString API remarks explicitly advise against using SecureString for new .NET (Core) development or migrations. On modern .NET outside .NET Framework on Windows, its internal char[] is unencrypted in process memory. Because neither operating systems nor managed SSH libraries consume SecureString directly, call sites must decrypt or convert it into plaintext (string, BSTR, ANSI, or Unicode) in user space. Microsoft recommends an opaque handle to credentials stored outside the process (for example, Windows DPAPI / Credential Manager). Where a synchronous library call requires plaintext and input already arrives as a string, Microsoft engineers in MSAL issue #2437 advise using string directly rather than wrapping it in SecureString, while encouraging library authors to offer char[] or ReadOnlySpan<char> overloads where feasible.A System.String secret cannot be reliably zeroed in managed .NET—cannot be done; residual risk documented. Clearing a string by pointer violates runtime immutability and risks crashing the runtime, especially with interned strings or future runtime changes, while leaving unrecoverable copies from UI bindings, GC compaction, encoding conversions, and downstream libraries. Recommended residual-risk wording for docs/security/threat-model.md:Residual Risk — Immutable Credential Strings (Managed .NET 10 / SSH.NET Boundary): Password and passphrase inputs collected via Avalonia UI prompts and passed to SSH.NET 2026.0.1 (PasswordAuthenticationMethod(string), PrivateKeyFile) traverse immutable System.String instances. Owned intermediate byte[]/char[] buffers are pinned on the POH and zeroed with CryptographicOperations.ZeroMemory immediately after use, while accidental interpolation or logging is blocked via the non-formattable SecretText wrapper and dual-stage redaction. Plaintext copies held by System.String, the .NET GC/JIT, OS swap/hibernation, native crash dumps, and SSH.NET internals cannot be deterministically erased from managed code.No built-in .NET 10 Roslyn CA rule was identified in available documentation that detects plaintext secret retention in string or missing CryptographicOperations.ZeroMemory calls. Static enforcement therefore pairs Microsoft.CodeAnalysis.BannedApiAnalyzers (RS0030)—blocking SecureString, Environment.GetEnvironmentVariables(), and WiresharkKeyLogFilePath—with the non-formattable SecretText struct (whose ToString() and TryFormat() return "[REDACTED]") and out-of-band gitleaks scanning.Recommended Design: Minimal Pinned Buffer HelperKeep this BCL-only primitive inside CsSshClient.Core (preserving its zero-runtime-NuGet invariant) alongside SecretText. Apply it strictly to owned transient decoding, KDF, or passphrase byte/char buffers; do not invent fake zeroizable wrappers around string. The type is intentionally non-thread-safe for single-owner using scopes.C#using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace CsSshClient.Core.Security;

/// <summary>
/// Pinned, POH-backed byte buffer for owned transient secrets (passphrase/key decoding).
/// Does not protect upstream System.String copies or downstream library copies.
/// </summary>
public sealed class PinnedSecretBuffer : IDisposable
{
    private readonly byte[] _bytes;
    private bool _disposed;

    private PinnedSecretBuffer(byte[] bytes) => _bytes = bytes;

    public Span<byte> Span
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _bytes.AsSpan();
        }
    }

    public static PinnedSecretBuffer Allocate(int byteLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(byteLength);
        return new PinnedSecretBuffer(
            byteLength == 0 ? [] : GC.AllocateArray<byte>(byteLength, pinned: true));
    }

    public static PinnedSecretBuffer FromUtf8(ReadOnlySpan<char> chars)
    {
        int byteCount = Encoding.UTF8.GetByteCount(chars);
        var buf = Allocate(byteCount);
        if (byteCount > 0)
        {
            Encoding.UTF8.GetBytes(chars, buf._bytes);
        }

        return buf;
    }

    public static void ZeroChars(Span<char> chars)
    {
        if (!chars.IsEmpty)
        {
            CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(chars));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_bytes.Length > 0)
        {
            CryptographicOperations.ZeroMemory(_bytes);
        }
    }
}
Tests and Risks (Zeroization)Owned-buffer erasure tests (via InternalsVisibleTo or minimal internal hook, Q9): Assert PinnedSecretBuffer.Dispose() zeroes every byte on both normal exit and exception unwind; verify double-dispose is idempotent and post-dispose .Span throws ObjectDisposedException; verify FromUtf8 handles ASCII and multi-byte Unicode without intermediate allocating GetBytes calls; verify ZeroChars zeroes UTF-16 char[] buffers completely.Canary redaction regression test: Run authentication-failure paths using a distinct wrong-secret canary (rig-wrong-secret-<guid>, never username == password) and assert zero plaintext, Base64, URL-encoded, or JSON-escaped occurrences in logs and exported diagnostic ZIPs.Key risks are POH fragmentation if a PinnedSecretBuffer outlives the authentication handshake (enforce short using scopes), accidental unpinned copying via buf.Span.ToArray() or Encoding.UTF8.GetString(buf.Span), and overclaiming "full memory zeroization" in security documentation when string inputs remain present.2. SSH.NET 2026.0.1 Secret-Holding, Advisory Check, and Disposal SurfaceAdvisory Status: No Upgrade ForcedUnder the constraint to retain SSH.NET 2026.0.1 unless an advisory forces a documented decision, checking 2026 CVEs clears 2026.0.1 as of December 23, 2026. NVD (CVE-2026-150233) confirms that the SCP path traversal flaw in ScpClient.Download(string, DirectoryInfo)—bypassing CVE-2026-48798 validation via unbalanced SCP E directory records (GHSA-h4g8-5qcx-7ccw, tracked by secondary aggregators cti.watch and sara-open.sirp.io at CVSS 6.0 Medium, not on CISA KEV, EPSS <1%)—affects versions < 2026.0.1 and is fixed in 2026.0.1. Vendor advisory radar OX Security tracks four total vulnerability ranges (CVE-2026-150233 fixed in 2026.0.1, CVE-2026-85756 High and CVE-2026-48798 High fixed in 2026.0.0, and CVE-2022-29245 Medium from May 2022) and lists no known vulnerabilities affecting 2026.0.1. NuGet package metadata (displayed for 2026.0.1) lists net10.0 dependencies on BouncyCastle.Cryptography (>= 2.7.0) and Microsoft.Extensions.Logging.Abstractions (>= 8.0.3), both of which remain continuously covered by NuGetAuditMode=all and dotnet package list --vulnerable --include-transitive.Secret-Holding Types, Disposal Surface, and Known IssuesTypeSecret Material HeldIDisposable StatusKnown Issues / Disposal BehaviorSshClient (BaseClient)References ConnectionInfo, active Session (KEX/cipher/MAC keys), _keepAliveTimerYesDispose() calls Disconnect() (sends SSH_MSG_DISCONNECT(1)), disposes Session and ciphers. Skips _connectionInfo.Dispose() when constructed with caller-owned ConnectionInfo (_ownsConnectionInfo == false).SessionNegotiated session keys, disposable server/client ciphers, MAC state, session IDYes (Session.cs)Disposes disposable cipher instances during Dispose(true).ShellStreamBuffered interactive PTY/channel bytes (may hold typed secrets or sudo output)YesOpen AB-BA deadlock (#1851): ShellStream.Dispose() locks _sync then Channel._messagingLock; concurrent SSH_MSG_CHANNEL_CLOSE locks in reverse.SftpClientTransport/session state plus SFTP buffersYes (SftpClient.cs)Only relevant if/when SFTP file transfer is wired.PasswordAuthenticationMethodPlaintext password string/bytes for SSH_MSG_USERAUTH_REQUEST(50)Verify locally in 2026.0.1 (release notes diff modifies AuthenticationMethod.Dispose())Issue sshnet/SSH.NET#1840 on sshnet/SSH.NET/issues: "Password authentication leaves plaintext password copies in managed memory" (opened Sep 29; year, open/closed status, and mitigation status unverified from the issue list alone).PrivateKeyFileDecrypted RSA/ECDSA/ED25519 key material and passphrase handlingVerify locally in 2026.0.1 (split into implementations in releases)Historical issue #402 covers empty passphrases (current status unverified). Prefer stream constructors and wipe owned buffers after construction.PrivateKeyAuthenticationMethodHolds PrivateKeyFile[] arrayVerify locally in 2026.0.1 (see AuthenticationMethod release diff)Tries keys sequentially until success or PartialSuccess.Agent-related types (CsSshClient.Ssh/Agent/*)Named-pipe / AF_UNIX handles only; signing runs out-of-processFirst-party owned (IDisposable / IAsyncDisposable)SSH.NET 2026.0.1 has no built-in client-side agent forwarding (open proposal #1865, Nov 11, 2026; out of scope). Never log SSH_AGENTC_SIGN_REQUEST(13) / SSH_AGENT_SIGN_RESPONSE(14).Because public release-diff excerpts show changes to AuthenticationMethod.Dispose() and PrivateKeyFile without listing full 2026.0.1 class signatures, inspect the locally restored Renci.SshNet.dll (for example with ilspycmd) to confirm exact IDisposable contracts before relying on them statically; runtime is IDisposable checks handle both cases safely.Recommended Disposal Order and Minimal C# ShapeDispose SshClient first without calling client.Disconnect() beforehand (BaseClient.Dispose() invokes Disconnect() once and joins the listener thread), then ShellStream (eliminating the concurrent SSH_MSG_CHANNEL_CLOSE callback race in #1851), then caller-owned ConnectionInfo, auth methods, and PrivateKeyFile objects inside the same sequential teardown task so an abandoned background timeout cannot race against disposed credentials. This fits SshNetSession, which implements IAsyncDisposable only.C#private int _disposed;

public async ValueTask DisposeAsync()
{
    if (Interlocked.Exchange(ref _disposed, 1) != 0)
    {
        return;
    }

    var cts = Interlocked.Exchange(ref _readCts, null);
    var stream = Interlocked.Exchange(ref _shellStream, null);
    var client = Interlocked.Exchange(ref _client, null);
    var readLoop = Interlocked.Exchange(ref _readLoop, null);
    var ownedCredentials = Interlocked.Exchange(ref _ownedCredentials, null); // ConnectionInfo, auth methods, PrivateKeyFiles

    try { cts?.Cancel(); }
    catch (ObjectDisposedException) { }

    // Dispose SshClient BEFORE ShellStream (workaround for sshnet/SSH.NET#1851).
    // Do NOT call client.Disconnect() first; BaseClient.Dispose() sends SSH_MSG_DISCONNECT once.
    // Dispose caller-owned credentials sequentially so a timed-out background Dispose()
    // cannot race against disposed credential objects.
    var teardownTask = Task.Run(() =>
    {
        try { client?.Dispose(); }
        catch (Exception ex) when (ex is ObjectDisposedException or SshException or SocketException) { }

        try { stream?.Dispose(); }
        catch (Exception ex) when (ex is ObjectDisposedException or SshException or IOException) { }

        if (ownedCredentials is not null)
        {
            foreach (var item in ownedCredentials)
            {
                if (item is IDisposable disposable)
                {
                    try { disposable.Dispose(); }
                    catch (ObjectDisposedException) { }
                }
            }
        }
    });

    try
    {
        await teardownTask.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
    }
    catch (TimeoutException)
    {
        // Abandon background thread-pool worker (IsBackground == true) so shutdown cannot hang.
        DebugLog.Emit(DiagnosticLevel.Basic, "ssh teardown timed out after 2s");
    }

    if (readLoop is not null)
    {
        try { await readLoop.WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); }
        catch { }
    }

    cts?.Dispose();
}
Tests and Risks (SSH.NET Boundary)Concurrent close stress test: Trigger remote exit / SSH_MSG_CHANNEL_CLOSE concurrently with DisposeAsync() repeatedly to guard against #1851 deadlocks.Double-dispose & single-disconnect test: Invoke DisposeAsync() concurrently from two threads and confirm SSH_MSG_DISCONNECT fires at most once with zero unhandled exceptions.Key-log ban test: Confirm SshNetLoggingConfiguration.WiresharkKeyLogFilePath remains banned at compile time via RS0030.Watch two SSH.NET 2026.0.1 behaviors: ConnectAsync(ct) ignores caller CancellationToken during synchronous KEX WaitOnHandle, so ConnectionInfo.Timeout must always stay explicitly bounded; and never dispose SshClient concurrently from another thread while ConnectAsync is still inside synchronous KEX. Track sshnet/SSH.NET#1840 and #1851 for future version bumps outside 0.2.17.3. Cross-Platform Local Path Confinement (.NET 10)Minimal Containment Predicate and Link WalkingProving a derived path remains under an allowlisted root requires combining Path.GetFullPath, Path.TrimEndingDirectorySeparator, trailing-separator prefix checking, Path.GetRelativePath (which canonicalizes via GetFullPath and uses OS path comparison), OS-specific StringComparison, and fail-closed symlink/reparse-point rejection across the root, every existing intermediate ancestor, and the leaf. Bare StartsWith(root) permits sibling-prefix escapes (C:\app\logs2\x matching C:\app\logs), while Path.GetFullPath alone on Windows does not expand 8.3 short names (PROGRA~1), reject alternate data streams (file.txt:ads), reject reserved DOS device names (CON, NUL), or block \\?\/\\.\/UNC device namespaces.Do not rely on Directory.ResolveLinkTarget(true) to chase and allow symlinks: on Windows, open issue dotnet/runtime#87516 documents that ResolveLinkTarget(true) returns a mangled path such as C:\CurrentDirectoryOfExecutable\UNC\server\share\sub when a directory symlink points to a UNC share. For CsSshClient.net diagnostics, known_hosts, and local profile confinement, rejecting any symlink or reparse point outright (checking both FileInfo.LinkTarget so dangling symlinks are caught without dereferencing and FileAttributes.ReparsePoint for Windows junctions/mount points) is simpler and safer.C#using System.IO;

namespace CsSshClient.Core.Security;

public static class PathConfinement
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static readonly HashSet<string> WindowsReservedDevices = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static bool TryResolveContainedPath(
        string allowlistedRoot,
        string candidatePath,
        out string canonicalPath,
        out string? failureReason,
        bool allowRoot = false,
        int minRelativeDepth = 0)
    {
        canonicalPath = string.Empty;
        failureReason = null;

        if (string.IsNullOrWhiteSpace(allowlistedRoot) || string.IsNullOrWhiteSpace(candidatePath))
        {
            failureReason = "empty_path";
            return false;
        }

        if (candidatePath.Contains('\0', StringComparison.Ordinal))
        {
            failureReason = "nul_byte";
            return false;
        }

        if (OperatingSystem.IsWindows() && HasDisallowedWindowsSyntax(candidatePath))
        {
            failureReason = "windows_unsafe_syntax";
            return false;
        }

        string trimmedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(allowlistedRoot));
        string rootWithSep = Path.EndsInDirectorySeparator(trimmedRoot)
            ? trimmedRoot
            : trimmedRoot + Path.DirectorySeparatorChar;

        string fullCandidate = Path.GetFullPath(
            Path.IsPathRooted(candidatePath)
                ? candidatePath
                : Path.Combine(trimmedRoot, candidatePath));

        bool isRoot = string.Equals(
            Path.TrimEndingDirectorySeparator(fullCandidate), trimmedRoot, PathComparison);

        if (isRoot)
        {
            if (!allowRoot)
            {
                failureReason = "root_not_allowed";
                return false;
            }
        }
        else if (!fullCandidate.StartsWith(rootWithSep, PathComparison))
        {
            failureReason = "outside_root_prefix";
            return false;
        }

        string relative = Path.GetRelativePath(trimmedRoot, fullCandidate);
        if (Path.IsPathRooted(relative) ||
            relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, PathComparison) ||
            relative.StartsWith("../", StringComparison.Ordinal))
        {
            failureReason = "outside_root_relative";
            return false;
        }

        if (!isRoot && minRelativeDepth > 0)
        {
            int depth = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries).Length;
            if (depth < minRelativeDepth)
            {
                failureReason = "below_min_depth";
                return false;
            }
        }

        if (!ValidateNoLinksToLeaf(trimmedRoot, fullCandidate, out failureReason))
        {
            return false;
        }

        canonicalPath = fullCandidate;
        return true;
    }

    private static bool HasDisallowedWindowsSyntax(string raw)
    {
        if (raw.StartsWith(@"\\?\", StringComparison.Ordinal) ||
            raw.StartsWith(@"\\.\", StringComparison.Ordinal) ||
            raw.StartsWith(@"\\", StringComparison.Ordinal) ||
            raw.StartsWith("//", StringComparison.Ordinal))
        {
            return true;
        }

        // Reject drive-relative paths such as "C:foo.txt".
        if (raw.Length >= 2 && char.IsAsciiLetter(raw[0]) && raw[1] == ':' &&
            (raw.Length == 2 || (raw[2] != '\\' && raw[2] != '/')))
        {
            return true;
        }

        // Reject Alternate Data Streams (':' anywhere except drive letter at index 1).
        int colonIdx = raw.IndexOf(':', StringComparison.Ordinal);
        if (colonIdx >= 0 && !(colonIdx == 1 && char.IsAsciiLetter(raw[0]) &&
                               raw.IndexOf(':', 2) < 0))
        {
            return true;
        }

        foreach (string segment in raw.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment is "." or "..") continue;
            if (segment.EndsWith('.') || segment.EndsWith(' ')) return true;

            int dotIdx = segment.IndexOf('.');
            string stem = dotIdx >= 0 ? segment[..dotIdx] : segment;
            if (WindowsReservedDevices.Contains(stem)) return true;
        }

        return false;
    }

    private static bool ValidateNoLinksToLeaf(string trimmedRoot, string fullCandidate, out string? reason)
    {
        reason = null;
        string? current = Path.TrimEndingDirectorySeparator(fullCandidate);
        while (current is not null)
        {
            try
            {
                // LinkTarget catches symlinks (including dangling ones) without dereferencing.
                if (new FileInfo(current).LinkTarget is not null)
                {
                    reason = "reparse_point_or_symlink";
                    return false;
                }

                FileAttributes attrs = File.GetAttributes(current);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    reason = "reparse_point_or_symlink";
                    return false;
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // Component does not exist yet; continue inspecting existing ancestors.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                reason = "stat_failed_closed";
                return false;
            }

            if (string.Equals(current, trimmedRoot, PathComparison))
            {
                break;
            }

            current = Path.GetDirectoryName(current);
        }

        return true;
    }
}
TOCTOU Realities and Missing BCL PrimitivesAs analyzed in a September 2026 LinuxSecurity write-up on CVE-2026-79994, a pathname is not a stable object identity: OS path resolution walks each component anew on every operation, so validating a path string before calling File.Open leaves a TOCTOU race if an attacker can replace an intermediate directory with a symlink between check and open. Even O_NOFOLLOW only blocks a symlink at the final component, not in intermediate directories.Pure managed .NET 10 BCL exposes no openat(dirfd, ...), no openat2(RESOLVE_BENEATH | RESOLVE_NO_SYMLINKS), no cross-platform O_NOFOLLOW flag in FileOptions, and no handle-based unlinkat—cannot be done in pure managed .NET BCL; residual risk documented. What is TOCTOU-safe in pure managed .NET is binding all subsequent operations to a single SafeFileHandle: open via File.OpenHandle (using FileMode.Open or FileMode.OpenOrCreate rather than Create/Truncate so an unexpected target is never clobbered prior to validation), wrap it in new FileStream(handle, access), and truncate via SetLength(0) only after checks pass. Closing the open-time race completely against hostile same-host writers requires native P/Invoke (openat2 / O_NOFOLLOW + /proc/self/fd/<fd> on Linux, or FILE_FLAG_OPEN_REPARSE_POINT + GetFinalPathNameByHandleW on Windows).Race-by-Race Handling Matrix (Path Confinement and TOCTOU)Race / Attack ScenarioFailure Mode with Naive Path CheckPure Managed .NET 10 HandlingResidual Risk / Native UpgradeIntermediate directory swapped with symlink between check and openAttacker swaps logs/ for symlink to ~/.ssh/ after validation (CVE-2026-79994 pattern)Fail-closed ancestor LinkTarget/ReparsePoint walk narrows window; owner-only 0700 dirs on UnixResidual race exists without Linux openat2 P/Invoke (directory-fd resolution).Final-component symlink swapped before overwriteFileMode.Create truncates symlink target outside rootOpen with FileMode.OpenOrCreate via File.OpenHandle; check links before open; truncate via SetLength(0) after validationBCL lacks O_NOFOLLOW; native O_NOFOLLOW (Linux) or FILE_FLAG_OPEN_REPARSE_POINT + GetFinalPathNameByHandleW (Windows) closes leaf race.File replaced after read-open before metadata/writeRe-opening by string path accesses a different objectReuse single SafeFileHandle in FileStream(handle, ...); inspect/read/write via handle onlyClosed for all post-open operations kept on the SafeFileHandle.Delete target swapped before File.DeleteFile.Delete(path) deletes swapped objectRequire allowlisted root + minRelativeDepth + ownership evidence (prefix/ext) + 0700 parent dirResidual race exists; BCL lacks unlinkat. Document if untrusted local users share parent dir.Windows 8.3 short-name alias bypassPath.GetFullPath leaves PROGRA~1 unexpandedStrict StartsWith(rootWithSep) fails closed if short name differs from canonical long rootExpand via Win32 GetFinalPathNameByHandleW / GetLongPathNameW if short-name inputs must succeed.Concurrent startup pruner vs active log/dump writerFile.Delete hits live dump or throws IOExceptionSkip files modified inside 30 s grace window; open logs with FileShare.Read | FileShare.Delete; catch IOExceptionClosed for sibling CsSshClient instances (Windows sharing + Unix TTL guard).Windows symlink targeting UNC shareResolveLinkTarget(true) returns mangled C:\...\UNC\... (dotnet/runtime#87516)Do not call ResolveLinkTarget; reject LinkTarget/ReparsePoint plus \\ / \\?\ / \\.\Closed when symlinks are denied by policy.Linux mount-point crossing inside allowlisted rootBind mount redirects subtree without creating a symlinkOwner-only 0700 dirsBCL has no st_dev check; requires native fstat / openat2(RESOLVE_NO_XDEV).Per-OS Behavior TableFilesystem PitfallWindows (Primary Dev Host)Debian Linux (Parity Rig)Case sensitivityCase-insensitive by default (StringComparison.OrdinalIgnoreCase; per-dir case sensitivity is rare NTFS opt-in)Case-sensitive (StringComparison.Ordinal); Foo and foo are distinct entriesSymlinks / reparse points / junctionsJunctions and symlinks carry FileAttributes.ReparsePoint; ResolveLinkTarget(true) hits #87516 on UNC targetsSymlinks follow POSIX rules; symlink loops fail with IOException (ELOOP); verify dangling-symlink LinkTarget handling in rig tests8.3 short names (~1)Not expanded by Path.GetFullPath; can evade naive denylistsNot applicableUNC & device paths (\\?\, \\.\)\\?\ skips normalization; \\.\ reaches devices/pipes; \\server\share triggers SMB accessNot applicable (\ is a valid filename character)Alternate Data Streams (file:ads)Hidden NTFS streams evade naive extension checksNot applicable (: is a valid filename character)Reserved device names (CON, NUL, COM1)CON.txt / NUL resolve to device objectsNot applicableTrailing dots / spacesSilently stripped by Win32 normalizationValid literal filename charactersMount-point crossings & hard linksVolume mount points carry ReparsePoint; hard links do notBind mounts are invisible to symlink checks; hard links bypass name-based ownershipUnix-domain socketsSupported on Win10+ (AF_UNIX)Pathname sockets carry service-dependent impact if reachedDelete/Overwrite/Read Guard Shape and LibrariesEvery file delete, overwrite, or read guard should require (1) passing TryResolveContainedPath against a fixed allowlisted app root (%LOCALAPPDATA%\CsSshClient / $XDG_STATE_HOME/CsSshClient / user-chosen export directory), (2) minRelativeDepth >= 1 for files and >= 2 for recursive directory deletion, and (3) ownership evidence (expected app filename prefix/extension such as debuglog-*.log or dump-*.txt, plus Unix 0600 file / 0700 dir modes). No maintained cross-platform .NET 10 NuGet library implementing openat2 plus Windows GetFinalPathNameByHandleW confinement was identified in the referenced documentation; keeping a ~130-line BCL helper inside CsSshClient.Core avoids unnecessary dependencies.Tests and Risks (Path Confinement)Cross-platform traversal & prefix tests: .. and mixed-slash traversal (..\secret, a/../../b), sibling prefix (logs2/a vs logs), filesystem root with allowRoot=false, NUL byte, and minRelativeDepth rejection.Windows-only syntax tests: Cross-drive D:\a vs C:\root, drive-relative C:foo, ADS (a.log:stream), \\?\C:\..., \\.\pipe\x, \\server\share\x, CON, NUL.log, trailing dot/space (a.log.), and junctions.OS parity & link tests: Case mismatch (Logs/A vs logs/a) passing on Windows and failing on Debian; file symlinks, intermediate directory symlinks, dangling symlinks, and Linux symlink loops all failing closed; concurrent symlink-swap mutation test during open/read.Watch two regressions: guard Windows-only : rejection strictly behind OperatingSystem.IsWindows() so valid Linux filenames containing colons still work; and check whether Debian power users symlink $XDG_STATE_HOME (~/.local/state)—if so, stop ValidateNoLinksToLeaf below a pre-validated root rather than rejecting a symlinked OS state parent, and document that boundary.4. Externally Launched URIs in Avalonia 12Documented Semantics and Launcher BehaviorLauncher.LaunchUriAsync(Uri) delegates on desktop platforms to Avalonia's BclLauncher.cs. Three primary GitHub issues in AvaloniaUI/Avalonia govern Linux behavior around the pinned 12.1.6 stack: #19702 (release 12.0.0) updated BclLauncher.cs to use ProcessStartInfo.ArgumentList; #20230 (closed via #21936 on August 12, 2026) documents that Avalonia 11.3.6 through 12.1 ran EscapeForShell on Linux xdg-open inputs, mangling URLs containing &, #, and ~ with backslashes (whether 12.1.6 includes #21936 must be verified on the Debian rig); and #23003 (12.2.0) notes Wayland launches xdg-open without XDG_ACTIVATION_TOKEN (a window-focus quirk, not a security bypass). Exact internal Windows (ShellExecute/UseShellExecute) and macOS (open) source lines of 12.1.6's BclLauncher.cs were not present in available documentation and should be checked locally if deeper auditing is required. Generally, passing an unallowlisted Uri to OS shell handlers allows registered protocol handlers (file:, ms-msdt:, search-ms:, javascript:, data:, ssh:, SMB paths) to invoke local applications or leak credentials.Recommended Allowlist and Minimal C# ShapeFor static About-window links, allowlist https only (permit http only if an existing hardcoded About link genuinely lacks TLS). Reject leading/trailing whitespace, C0/DEL/C1 control characters, backslashes, UserInfo (https://github.com@evil.example), IsFile/IsUnc, and non-well-formed strings; cap length; enforce a static DNS host allowlist populated strictly from the existing About-window URLs; and pass a freshly constructed new Uri(parsed.AbsoluteUri) to LaunchUriAsync.C#using Avalonia.Platform.Storage;

namespace CsSshClient.Desktop.Services;

public static class SafeExternalUriLauncher
{
    private const int MaxUriLength = 2048;

    private static readonly HashSet<string> AllowedAboutHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "www.nuget.org"
        // Populate strictly from the existing static About-window links.
    };

    public static bool TryValidateExternalUri(
        string? rawUrl,
        IReadOnlySet<string>? allowedHosts,
        out Uri? safeUri)
    {
        safeUri = null;
        if (string.IsNullOrEmpty(rawUrl) || rawUrl.Length > MaxUriLength)
        {
            return false;
        }

        if (char.IsWhiteSpace(rawUrl[0]) || char.IsWhiteSpace(rawUrl[^1]))
        {
            return false;
        }

        foreach (char c in rawUrl)
        {
            if (c < 0x20 || c == 0x7F || (c >= 0x80 && c <= 0x9F) || c == '\\')
            {
                return false;
            }
        }

        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var parsed) ||
            !parsed.IsWellFormedOriginalString() ||
            parsed.IsFile ||
            parsed.IsUnc ||
            !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(parsed.UserInfo) ||
            string.IsNullOrWhiteSpace(parsed.DnsSafeHost))
        {
            return false;
        }

        if (allowedHosts is not null)
        {
            if (parsed.HostNameType != UriHostNameType.Dns || !allowedHosts.Contains(parsed.DnsSafeHost))
            {
                return false;
            }
        }
        else if (parsed.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
        {
            return false;
        }

        return Uri.TryCreate(parsed.AbsoluteUri, UriKind.Absolute, out safeUri);
    }

    public static async Task<bool> LaunchAboutLinkAsync(ILauncher launcher, string? rawUrl)
    {
        if (!TryValidateExternalUri(rawUrl, AllowedAboutHosts, out var safeUri) || safeUri is null)
        {
            return false;
        }

        return await launcher.LaunchUriAsync(safeUri).ConfigureAwait(false);
    }
}
Tests and Risks (URI Launching)Positive & Linux regression tests: Assert every real About-window HTTPS URL passes validation, and manually click/smoke-test a URL containing ?a=1&b=2#frag and ~ on Debian Linux to verify whether Avalonia 12.1.6 exhibits #20230.Negative scheme/parser tests: Reject http://, file:///etc/passwd, file://server/share, ms-msdt:/id, search-ms:query=..., javascript:alert(1), data:text/html,..., ssh://user@host, https://github.com@evil.example,  https://github.com, https://github.com\r\n, backslashes, >2048 characters, IP literals when allowedHosts is set, and unlisted hosts.IsWellFormedOriginalString() rejects unescaped Unicode IRIs and literal spaces—desirable for static About links. Confirm every existing About-window URL against AllowedAboutHosts before shipping so no legitimate link fails silently.5. Analyzer Security Policy for .NET 10CA Rule Status, Evidence Limits, and Recommended .editorconfigCurrent Microsoft Learn quality-rules pages directly confirm CA5397 (Do not use deprecated SslProtocols values) and CA5401 (Do not use CreateEncryptor with non-default IV), while older roslyn-analyzers issue listings (#4916) reference CA3001–CA3012, CA3061, CA3075–CA3077, CA3147, CA5350, CA5351, and CA5358. However, the complete .NET 10 SDK AnalysisMode=Recommended default-severity matrix—and confirmation of whether any individual rule in CA5350, CA5351, CA5358, CA5397, CA5401, CA5402, CA2000, CA2002, or the CA3000-series was deprecated, removed, or re-leveled in .NET 10—was unavailable in the referenced docs. Verify exact SDK defaults locally by inspecting AnalysisLevel_10_0_Recommended.globalconfig under <dotnet-sdk>/sdk/<version>/Sdks/Microsoft.NET.Sdk/analyzers/build/config/.Keep AnalysisMode=Recommended (Q8) and pin the targeted security/disposal rules explicitly in the single root .editorconfig (never split into .roslynatorconfig, which MSBuild and roslynator analyze ignore) so upgrades cannot silently soften or flood severities:Ini, TOML[src/**/*.cs]
# P0: Deadlocks, async safety, and banned APIs
dotnet_diagnostic.VSTHRD002.severity = warning
dotnet_diagnostic.VSTHRD100.severity = warning
dotnet_diagnostic.VSTHRD110.severity = warning
dotnet_diagnostic.RS0030.severity = warning

# Explicit crypto & TLS pins (confirm clean build under TreatWarningsAsErrors)
dotnet_diagnostic.CA5350.severity = warning   # Weak crypto algorithms
dotnet_diagnostic.CA5351.severity = warning   # Broken crypto algorithms
dotnet_diagnostic.CA5358.severity = warning   # Unsafe cipher modes
dotnet_diagnostic.CA5397.severity = warning   # Deprecated SslProtocols
dotnet_diagnostic.CA5401.severity = warning   # CreateEncryptor non-default IV
dotnet_diagnostic.CA5402.severity = warning   # CreateEncryptor default IV

# Disposal & locking: stage CA2000 at suggestion in UI/DI layers; enforce in CsSshClient.Ssh
dotnet_diagnostic.CA2000.severity = suggestion
dotnet_diagnostic.CA2002.severity = warning

# Injection/path rules: keep at suggestion until triaged for false positives
dotnet_diagnostic.CA3003.severity = suggestion
dotnet_diagnostic.CA3006.severity = suggestion

[src/CsSshClient.Ssh/**/*.cs]
dotnet_diagnostic.CA2000.severity = warning
dotnet_diagnostic.VSTHRD111.severity = warning

# Keep XML doc-comment churn deferred in the desktop app
dotnet_diagnostic.RCS1140.severity = silent
dotnet_diagnostic.RCS1141.severity = silent
dotnet_diagnostic.RCS1142.severity = silent
dotnet_diagnostic.RCS1181.severity = silent

[**/obj/**]
generated_code = true
[**/*.{g,g.i,Designer}.cs]
generated_code = true
Disable documented Meziantou.Analyzer 3.0.359 duplicates of CA* rules explicitly in .editorconfig using Meziantou's official mapping, and avoid promoting crypto/disposal rules in tests/**/*.cs where synthetic test vectors or short-lived mocks are intentional.BannedSymbols.txt Entries (Rule RS0030)Keep BannedSymbols.txt concise and tied to concrete security policies, noting the known BannedApiAnalyzers caveats around namespace bans (#2748) and exact XML DocID signatures (#2747):M:System.Environment.GetEnvironmentVariables;Do not dump unfiltered environment variables into logs or diagnostics.P:Renci.SshNet.Logging.SshNetLoggingConfiguration.WiresharkKeyLogFilePath;Key logging is prohibited in CsSshClient.net.T:System.Security.SecureString;Per DE0001, SecureString is unencrypted on modern .NET; use owned PinnedSecretBuffer or documented string boundaries.T:System.Security.Cryptography.MD5;Weak/broken hash algorithm (verify no legacy SSH fingerprint display helper requires it first).T:System.Security.Cryptography.SHA1;Weak hash algorithm (verify no legacy compatibility path requires it first).T:System.Security.Cryptography.DES;Broken symmetric cipher.T:System.Security.Cryptography.TripleDES;Weak/legacy symmetric cipher.T:System.Security.Cryptography.RC2;Broken symmetric cipher.Hold off banning System.Random globally if UI, backoff jitter, or test helpers use it legitimately; enforce RandomNumberGenerator for security-sensitive tokens, nonces, and canaries via code review or a scoped ban inside CsSshClient.Ssh if needed.Third-Party Security Analyzers AssessmentThe existing analyzer stack in Directory.Build.props—built-in .NET 10 SDK analyzers (EnableNETAnalyzers=true), Roslynator.Analyzers 5.1.0 (Apache-2.0), Meziantou.Analyzer 3.0.359 (MIT), Microsoft.VisualStudio.Threading.Analyzers 18.13.4 (MIT), and Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0—covers the recommended free, open-source baseline. Do not add SecurityCodeScan.VS2019 (5.6.7, LGPL-3.0-or-later, last updated September 2022, lagging .NET 10 syntax), SonarAnalyzer.CSharp (switched to source-available SSALv1 in November 2024 rather than an OSI open-source license), or ErrorProne.NET.CoreAnalyzers (0.1.2, 2018, stale). Do not add a separate Microsoft.CodeAnalysis.NetAnalyzers NuGet package either, since the .NET 10 SDK ships built-in NetAnalyzers; no maintained Microsoft standalone SecurityAnalyzers package was identified in available documentation.Tests and Risks (Analyzers)Compile-time RS0030 smoke test: Verify builds fail on temporary test references to WiresharkKeyLogFilePath, GetEnvironmentVariables(), and SecureString.Gate script sequencing check: Run dotnet build-server shutdown before bumping analyzer packages, execute dotnet restore -> dotnet build --no-restore -> roslynator analyze sequentially, and parse warning/error counts in SARIF rather than relying on roslynator analyze exit code 1 on hidden excluded diagnostics.Risks include warning floods if CA2000 is promoted globally under TreatWarningsAsErrors=true (stage it in CsSshClient.Ssh first) and breaking legacy fingerprint-display code if MD5 or SHA1 appears in a non-cryptographic formatter.6. Supply-Chain Gates (.NET 10, NuGet, gitleaks, OSV-Scanner)NuGet Audit and dotnet package list --vulnerablePer Microsoft Learn's auditing-packages docs (.NET 10 SDK 10.0.100+ / NuGet 7.0), dotnet package list --vulnerable is the current form alongside dotnet list package --vulnerable, which remains documented without a hard deprecation failure shown; several developer write-ups frame dotnet package list --vulnerable --include-transitive as the .NET 10+ command and dotnet list package as .NET 9 and earlier. Updating tools/dev.ps1 audit to dotnet package list --vulnerable --include-transitive aligns with .NET 10 conventions. NuGet 7.0 also extended NuGetAuditSuppress to packages.config alongside PackageReference; any suppression entry should carry the GHSA URL, rationale, and review expiry.Baseline policy mismatch: Directory.Build.props sets NuGetAudit=true, NuGetAuditMode=all, NuGetAuditLevel=moderate, and TreatWarningsAsErrors=true. Whenever dotnet restore runs online, a moderate vulnerability therefore already breaks dev.ps1 check—stricter than dev.ps1 audit's High/Critical failure bar. Reconcile that intentionally: either document that online restores fail fast on Moderate+ advisories, or align NuGetAuditLevel=high while reporting Moderate advisories inside check-security.Lock Files (RestorePackagesWithLockFile / RestoreLockedMode)Lock files pin transitive package resolution and hashes to counter silent upstream drift (OWASP A03:2025). However, multi-target and multi-RID .NET apps multiply lock-file sections per TFM/RID and are vulnerable to implicit RID inference churn: as illustrated by NuGet/Home#12711 (a 2023 .NET Framework 4.8 issue closed as by-design, later cited by a SonarSource commit disabling automatic RID inference for cross-platform lockfiles), tooling injecting win-arm64 implicitly triggers NU1004: The project's runtime identifiers have changed unless <RuntimeIdentifiers> is declared explicitly. No .NET 10-specific lock-file churn benchmark was found in the referenced documentation. Consequently, Q7 (measured spike) is right: declare explicit <RuntimeIdentifiers> on app projects in a branch (e.g., win-x64;linux-x64), generate packages.lock.json, test --locked-mode restore on both Windows and Debian Linux, and defer lockfiles if native-asset/RID churn persists without a CI gate to enforce them.OSV-Scanner v2 (Evidence Gap Flagged)Although google/osv-scanner (Apache-2.0) is noted as a free local SCA and SPDX license checker (osv-scanner --licenses="MIT,Apache-2.0,BSD-3-Clause" . in project notes), exact OSV-Scanner v2 CLI subcommands, NuGet Directory.Packages.props vs packages.lock.json parsing coverage, and GitHub Actions pin scanning were not verified from primary v2 documentation. Before hardcoding flags in tools/dev.ps1, run osv-scanner --version and osv-scanner --help (and scan source --help if present) locally, and test whether an unlocked .csproj repo actually yields non-zero NuGet packages scanned—if OSV-Scanner only parses packages.lock.json for NuGet, running it unlocked produces a dangerous silent false negative. Skip cleanly when absent.Gitleaks v8.30.1, Pre-Commit vs On-Demand, and Remediationgitleaks v8.30.1 (MIT, released March 2026—March 20 on GitHub release metadata / March 21 on mirrors) remains viable for local scanning, but carries a 2026 lifecycle caveat: its README explicitly announces "I'm not merging new features into Gitleaks. Future releases will be security patches only. I'm shifting my focus to Betterleaks". Its MIT successor Betterleaks stays .gitleaks.toml/.gitleaksignore-compatible in v1 (mirrored README), but v2 introduces breaking CLI changes (fs replaces dir, --baseline-path and SARIF output are removed, and stdin --git-diff replaces --pre-commit, per docs/v2_migration.md). Stay on gitleaks v8.30.1 now to avoid v2 churn (avoiding gitleaks-action, which carries separate license terms), and note #2058: tag v8.30.1 sits on a dangling commit (83d9cd6) unreachable from master, which causes pre-commit autoupdate to downgrade to v8.30.0.As documented in a practitioner guide (bicov.pro), since v8.19 the canonical commands are gitleaks git (history), gitleaks dir (working tree, extracted archives, or unpacked diagnostic ZIPs), and gitleaks stdin, while detect and protect are hidden legacy aliases. Always pass --redact so output never echoes secret values. For .NET test fixtures (fake PEMs, .ppk files, canary strings), prefer scoped fingerprint entries in .gitleaksignore (commit/path/rule/line only—no secret value) or tightly anchored [allowlist] rules in .gitleaks.toml. Do not commit --baseline-path JSON files: despite one cheatsheet suggesting committing baselines, the bicov.pro guide warns that baseline JSON reports contain the raw secret values they record. Because open issue titles in the Gitleaks tracker flag edge cases where gitleaks dir path allowlists skip whole files and gitleaks git --pre-commit --staged can skip certain staged text files, combine optional local pre-commit hooks with full on-demand gitleaks git and gitleaks dir runs inside check-security rather than relying on staged hooks alone.When a real secret is found, execute the non-negotiable remediation sequence (per course lab notes at Portland State University and industry guides):Rotate and revoke the credential immediately at the provider—deletion does not invalidate a leaked secret, and public pushes are scraped quickly.Audit provider access logs for unauthorized use.Fix the root cause by moving the value to a secret store, updating .gitignore, and enabling local pre-commit scanning.Rewrite history only as cleanup, not remediation, with git filter-repo (separate install requiring Git >= 2.36.0, Python >= 3.6, and a fresh clone); forks, clones, caches, and GitHub commit-hash caches retain old commits indefinitely.Minimal check-security CompositionStepTool & Command ShapeMissing-Tool / Offline PolicyExit / Report Artifact (gitignored tools/.analysis/security/)1. NuGet SCAdotnet package list --vulnerable --include-transitive (verify --format json on local SDK 10.0.404 before parsing JSON)Warn if offline; never swallow parse errorsFAIL on High/Critical (report Moderate+); nuget-audit.json or .txt2. Repo Secret Scan (History)gitleaks git --redact --report-format json --report-path tools/.analysis/security/gitleaks-git.jsonSkip cleanly with WARN: gitleaks not installed (exit 0)FAIL on unignored finding; gitleaks-git.json3. Tree / Diag ZIP Scangitleaks dir <path> --redact --no-banner --report-format json --report-path tools/.analysis/security/gitleaks-dir.json (clean tree or unpacked sample ZIP outside active write paths)Skip cleanly when absentFAIL on finding; gitleaks-dir.json4. Optional OSV-ScannerVerified v2 CLI confirmed via local osv-scanner --helpSkip cleanly when absentWarn/FAIL per High/Critical policy; osv.json5. Policy Sanity CheckPowerShell check verifying BannedSymbols.txt & .gitleaksignore presence and confirming no .gitleaks-baseline*.json is git-trackedBuilt-in (never skips)FAIL if baseline JSON or dump artifact is trackedTests and Risks (Supply Chain)Gitleaks canary & clean-skip tests: Place a synthetic secret in an untracked temp dir (never commit it), run gitleaks dir --redact, assert non-zero exit and zero secret plaintext on stdout; scan a clean unpacked CsSshClient-diag-*.zip and assert exit 0; run check-security with gitleaks and osv-scanner absent from PATH and assert exit 0 with clear skip warnings.Watch for silent false negatives if OSV-Scanner ignores unlocked .csproj files, accidental commits of gitignored gitleaks-*.json or baseline files, and pre-commit autoupdate downgrading gitleaks v8.30.1 (#2058).7. Threat-Model Completeness for a GUI SSH ClientMethodology and Reference ChecklistsAnchor docs/security/threat-model.md (Q3) on per-boundary threat modeling mapped against two current 2025/2026 OWASP releases. First, OWASP ASVS 5.0.0 launched at Global AppSec EU in May 2025 (primary OWASP Impact Report 2025); secondary compliance guides report May 30, 2025, 345 testable requirements across 17 chapters, Levels 1–3, full renumbering from 4.0.3 (do not cite legacy 4.0.3 IDs such as V2.1.1), and new requirements to document security decisions. Second, OWASP Top 10:2025 became the current edition on December 24, 2025 (superseding 2021, per secondary summary of OWASP's project page). Use it as an awareness checklist—not a test standard—focusing on new categories A03:2025 Software Supply Chain Failures and A10:2025 Mishandling of Exceptional Conditions (fail-open checks, leaked error state), plus A01:2025 (now covering SSRF and CWE-22 path traversal), A04:2025 (Cryptographic Failures), and A09:2025 (Security Logging and Alerting Failures).External primary docs for STRIDE, LINDDUN, OWASP MASVS, RFC 4251, and OpenSSH security guidance were not retrieved in the research set (only RFC 4252 §5.1 auth failure semantics appear in project notes). Treat STRIDE as the boundary enumeration lens, LINDDUN as a privacy lens for diagnostics exports, MASVS only loosely (mobile-focused), and RFC 4251 / OpenSSH docs as baseline SSH protocol references to cite after direct verification.Trust-Boundary Checklist DeltaTrust BoundaryCovered in Verified BaselineMissed Threats / Hardening Delta for docs/security/threat-model.mdClipboard / OSC 52Per-profile gates (AllowOsc52Write=false, AllowOsc52Read=true), payload capsAudit AllowOsc52Read=true default immediately. Verify direction semantics in XtermSharp.Net; if Read allows a remote host to read the local clipboard via OSC 52 ?, it exposes passwords/MFA tokens copied from other apps. Log metadata only (dir, sel, bytes, allowed).Hyperlinks / OSC 8Not listed in baselineMalicious remote output can emit deceptive OSC 8 links pointing to file:, ms-msdt:, or phishing HTTPS. Verify whether XtermSharp.Net handles OSC 8; if ever enabled, route through SafeExternalUriLauncher + confirmation UI.Host-key prompts & TOFUFails closed without callback; CLI rejects StrictHostKeyChecking=noC0/C1 control-char or homoglyph spoofing in banners/hostnames; warning fatigue; confirm KnownHostsVerifier enforces path confinement and owner-only permissions.SSH agent socket / pipeOpenSSH pipe/socket implemented; -A forwarding out of scopeWindows pipe squatting/ACL checks; raw SSH_AUTH_SOCK path leaking local username in logs; never log SSH_AGENTC_SIGN_REQUEST(13) / SSH_AGENT_SIGN_RESPONSE(14) blobs.File transfer (SFTP/SCP)Status in 0.2.17 unconfirmed (FileTransferService noted as planned/separate)Document CVE-2026-150233, CVE-2026-48798, and CVE-2026-85756 as mandatory gates before shipping any SFTP/SCP download flow, reusing PathConfinement.Diagnostics bundles & native dumpsUnix 0600/0700 via DiagnosticsFileSecurity; opt-in native dump designConfirm Windows user-only DACLs under %LOCALAPPDATA%; dual-stage write+export redaction against tampered disk logs; RegexOptions.NonBacktracking ReDoS guard; C0/C1 stripping; WiresharkKeyLogFilePath banned.Local profile & known_hosts storageOnly diagnostics ACLs noted in baselineConfirm known_hosts and session profiles enforce owner-only permissions on Unix (0600/0700) and Windows, survive PathConfinement, and never persist plaintext credentials.Font loading / SkiaSharp / HarfBuzzSkiaSharp >= 3.119.4 pulled by Avalonia.Skia 12.1.6Untrusted Unicode sequences hitting native SkiaSharp/HarfBuzz/font-fallback paths (fuzz via SharpFuzz); avoid loading fonts from world-writable dirs.External URI launchingMissing allowlist in About windowEnforce SafeExternalUriLauncher (https + static DNS host allowlist); test Avalonia 12.1.6 #20230 behavior on Debian.Terminal escape & banner streamsPayload caps in XtermSharp.NetDrop SSH_MSG_CHANNEL_DATA(94/95) in Trace logs; strip C0/C1 controls from SSH-2.0-* banners and disconnect strings.Supply chain (A03:2025)NuGetAudit=true, audit scriptTransitive deps (BouncyCastle.Cryptography, SkiaSharp native assets), dev PowerShell scripts, unlocked restore drift, Gitleaks maintenance-mode watch.Exception / fail-open paths (A10:2025)TOFU fails closedAudit every catch in KnownHostsVerifier, PathConfinement, SafeExternalUriLauncher, and OSC 52 gating to ensure failures fail closed.8. Alternate Viewpoints, Impossible-in-.NET Inventory, and Constraint AuditThree Contested Engineering Trade-OffsManaged-code zeroization (theatre vs. defense-in-depth): The strongest case that managed zeroization is security theatre is straightforward: with Avalonia TextBox.Text returning string, PasswordAuthenticationMethod(string) consuming string, SSH.NET#1840 flagging retained plaintext password copies, a moving GC, JIT register spills, OS pagefiles, and native crash dumps, an attacker reading live memory or dumps still recovers plaintext. Over-engineered "secure memory" wrappers risk POH fragmentation and false audit assurance. The strongest counter-case is exposure-window reduction: post-incident dumps, swap files, or hibernation images captured after authentication contain fewer recoverable KDF/passphrase/key intermediates when owned buffers are pinned and wiped via CryptographicOperations.ZeroMemory (note that swap exposure itself is referenced in community commentary rather than a formal .NET benchmark). Verdict: keep Q2—zero owned byte[]/char[] buffers with zero external packages, never touch string pointers or SecureString, and document residual risk candidly.Lock files (RestorePackagesWithLockFile / RestoreLockedMode): Supporters highlight reproducible restores, exact hash verification, protection against silent transitive hijacking (A03:2025), and deterministic SCA inputs. Skeptics point to NU1004 RID-inference churn (NuGet/Home#12711), cross-OS Windows/Linux graph divergence, and maintenance friction when no CI enforces --locked-mode. Verdict: keep Q7—run a bounded dual-OS measurement spike with explicit <RuntimeIdentifiers> before committing or deferring.Adding audit to everyday dev.ps1 check vs. separate check-security: Putting audit in check surfaces new CVEs immediately. Keeping it inside check-security preserves an offline, deterministic inner-loop check insulated from network outages, missing optional tools, and external advisory churn on untouched code. Verdict: keep Q4, while explicitly documenting that online dotnet restore already enforces NuGetAuditLevel=moderate under TreatWarningsAsErrors=true.Additional Research Angle: Out-of-Process Credential IsolationFollowing Microsoft's DE0001 / SecureString guidance suggests a broader architectural alternative: rather than trying to scrub secrets inside the GUI process that parses untrusted terminal streams, fonts, and Avalonia UI trees, isolate long-lived keys and credentials in an out-of-process helper. CsSshClient.net already achieves this whenever users authenticate through OpenSSH's named-pipe or AF_UNIX agent, where private keys never enter the Avalonia process. Native OS keyring integration (Windows DPAPI / Credential Manager, Linux Secret Service) belongs on the post-0.2.17 roadmap rather than inside this hardening-only pass.Genuinely Impossible in Managed .NET 10The following guarantees cannot be done; residual risk documented: safely zeroing System.String instances (immutability and interning prohibit safe mutation); preventing GC, JIT, or CPU-register copies of unpinned or string-originating secrets (or guaranteeing stack-promoted arrays wipe on return); preventing OS swap, pagefile, hibernation, or native .dmp/coredump.* capture of live process memory via pure managed BCL APIs; erasing plaintext copies retained inside SSH.NET 2026.0.1 internals (#1840); and atomic openat2(RESOLVE_BENEATH | RESOLVE_NO_SYMLINKS), O_NOFOLLOW, or unlinkat traversal using only managed .NET 10 BCL APIs (requires native platform P/Invoke; pure managed checks leave an irreducible TOCTOU window).Constraint-Violation FlagsChanges to the AllowOsc52Read=true default would alter existing UX/behavior—do not flip it silently in 0.2.17; document the threat-model finding and request explicit approval. Adding OS keyring integration, agent forwarding (-A), SSH.NET version upgrades, crypto-policy reordering, or GitHub Actions CI security workflows would violate the 0.2.17 hardening-only, local-only, and pinned-SSH.NET constraints. Native P/Invoke for openat2 / GetFinalPathNameByHandleW is optional defense-in-depth and should stay deferred unless same-host symlink racers are explicitly in scope. Adopting Betterleaks v2, SecurityCodeScan.VS2019, SonarAnalyzer.CSharp, or gitleaks-action would violate churn, licensing, or freshness criteria.9. Decision Matrix (Q1–Q9)DecisionVerdictOne-Line EvidenceQ1 (full pass: threat model + checklist + targeted fixes + supply-chain gates)KeepCloses high-ROI 0.2.17 gaps (LaunchUriAsync, #1851 teardown, path guard, scanners) with zero UX/CI/upgrade creep.Q2 (keep string prompt contract; zero owned byte[]/char[]; document SSH.NET boundary)Keepstring cannot be safely zeroed, SecureString is unencrypted/discouraged (DE0001), and SSH.NET retains copies (#1840).Q3 (lasting docs/security/threat-model.md)KeepAligns with OWASP ASVS 5.0.0's emphasis on documenting security decisions and residual risks.Q4 (separate check-security instead of adding audit to check)Keep (document NuGetAudit overlap)Keeps inner-loop check offline/deterministic while acknowledging online dotnet restore still runs NuGetAudit (moderate+).Q5 (gitleaks as secret scanner)Keep (watch Betterleaks)gitleaks v8.30.1 (MIT) covers git/dir --redact, though it is security-patches-only while Betterleaks v2 stabilizes.Q6 (optional OSV-Scanner wrapper beside NuGet audit)Keep (verify v2 CLI locally)Clean skip-when-absent Apache-2.0 second opinion; verify exact v2 flags and unlocked-NuGet parsing locally.Q7 (evaluate lock-file mode with measured evidence)KeepMeasures cross-OS NU1004 RID churn (NuGet/Home#12711) before adopting or deferring RestoreLockedMode.Q8 (keep AnalysisMode=Recommended; triage crypto/dispose rules; justified BannedSymbols)KeepExplicit .editorconfig pins + narrow BannedSymbols.txt (incl. SecureString) avoid warning floods under TreatWarningsAsErrors=true.Q9 (test zeroization via internals access or minimal internal hook)KeepDeterministically verifies owned PinnedSecretBuffer/char[] erasure without overclaiming GC/stack wiping.10. Additional Tools Worth AdoptingTool / PackageLicense (Verify if Marked)Role in CsSshClient.net 0.2.17LinkMicrosoft.Diagnostics.Runtime (ClrMD)Check repo/NuGetNon-suspending (suspend: false) hang/shutdown snapshots (dump-*.txt)GitHub / DeepWikiMicrosoft.CodeAnalysis.BannedApiAnalyzers (5.6.0)Check repo/NuGetAlready installed; enforces RS0030 bans (WiresharkKeyLogFilePath, GetEnvironmentVariables, SecureString)NuGetRoslynator.Analyzers (5.1.0) & DotNet.Cli (1.0.2)Apache-2.0Already installed / CLI SARIF analysis gate (parse warning/error lines, not exit code 1 alone)GitHub / CLI NuGetMeziantou.Analyzer (3.0.359)MITAlready installed; security/correctness/disposal rules with CA duplicate silencingGitHubMicrosoft.VisualStudio.Threading.Analyzers (18.13.4)MITAlready installed; VSTHRD002/100/110/111 async deadlock preventionNuGetGitleaks CLI (v8.30.1)MITLocal offline secret scanner (git/dir --redact); security-patches-only maintenanceGitHub / ReleasesBetterleaks (future watch item)MIT (reported)Active successor by Gitleaks' author; evaluate once v2 CLI stabilizesMirrored README / v2 MigrationGoogle OSV-ScannerApache-2.0Optional skip-when-absent SCA & SPDX license check (verify v2 CLI flags locally)GitHubSemgrep CE (deferred/optional)LGPL-2.1 (engine)Local offline custom YAML rules (semgrep scan) if pattern checks outgrow BannedSymbols.txtSemgrep CEdotnet-stack / createdump / ProcDump / WERCheck Microsoft termsPost-mortem hang & crash triage (exclude raw .dmp/coredump.* from default bundles)dotnet-stack / createdump / ProcDump / WERCycloneDX .NET / ArchUnitNET (deferred)Check CycloneDX / Apache-2.0 (ArchUnitNET)Optional SBOM generation and layer-boundary architecture tests (CsSshClient.Core zero-NuGet invariant)CycloneDX / ArchUnitNET