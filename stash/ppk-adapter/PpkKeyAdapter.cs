using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace LightSshClient.Ssh;

/// <summary>
/// Adapter (Adapter pattern) that loads SSH private keys for SSH.NET.
/// SSH.NET natively parses OpenSSH/PEM keys but not PuTTY <c>.ppk</c> files,
/// so this class detects the format and converts <c>.ppk</c> v2/v3 keys —
/// including passphrase-protected ones — into an in-memory unencrypted
/// <c>openssh-key-v1</c> PEM stream that <see cref="PrivateKeyFile"/> accepts.
/// Spec: <c>docs/prompt/0.1.0/02-ssh-and-ppk-spec.md</c> §4. Key material never touches disk.
/// </summary>
public static class PpkKeyAdapter
{
    private const string PpkV2Header = "PuTTY-User-Key-File-2:";
    private const string PpkV3Header = "PuTTY-User-Key-File-3:";
    private const string MacKeyLabel = "putty-private-key-file-mac-key";

    /// <summary>
    /// Loads a private key from <paramref name="path"/>. OpenSSH/PEM files are passed
    /// straight to SSH.NET; PuTTY <c>.ppk</c> v2/v3 files are parsed and converted.
    /// </summary>
    /// <param name="path">Path to the private key file.</param>
    /// <param name="passphrase">Passphrase for encrypted keys; <c>null</c> for unencrypted.</param>
    /// <exception cref="SshPassPhraseNullOrEmptyException">
    /// The key is encrypted but no passphrase was supplied — the UI should prompt and retry.
    /// </exception>
    /// <exception cref="CryptographicException">Wrong passphrase or corrupted key file.</exception>
    /// <exception cref="InvalidDataException">Unrecognized or malformed key file format.</exception>
    public static PrivateKeyFile LoadPrivateKey(string path, string? passphrase = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var text = File.ReadAllText(path);
        var firstLine = text.AsSpan().TrimStart();
        var lineEnd = firstLine.IndexOfAny('\r', '\n');
        firstLine = lineEnd >= 0 ? firstLine[..lineEnd] : firstLine;

        // Native formats: SSH.NET parses OpenSSH ("BEGIN OPENSSH PRIVATE KEY")
        // and PEM ("BEGIN RSA/EC PRIVATE KEY") itself — no conversion needed.
        if (firstLine.StartsWith("-----BEGIN "))
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
            return new PrivateKeyFile(stream, passphrase);
        }

        // PuTTY formats: convert to OpenSSH in memory.
        if (firstLine.StartsWith(PpkV2Header))
        {
            return LoadPpk(text, version: 2, passphrase);
        }

        if (firstLine.StartsWith(PpkV3Header))
        {
            return LoadPpk(text, version: 3, passphrase);
        }

        throw new InvalidDataException($"Unrecognized private key format in '{path}'.");
    }

    /// <summary>Parses a .ppk document, decrypts/verifies it, and wraps it as OpenSSH PEM.</summary>
    private static PrivateKeyFile LoadPpk(string text, int version, string? passphrase)
    {
        var ppk = PpkFile.Parse(text, version);
        var encrypted = !string.Equals(ppk.Encryption, "none", StringComparison.OrdinalIgnoreCase);

        if (encrypted && !string.Equals(ppk.Encryption, "aes256-cbc", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Unsupported PPK encryption '{ppk.Encryption}'.");
        }

        if (encrypted && string.IsNullOrEmpty(passphrase))
        {
            // Distinct exception type so the UI can prompt for the passphrase and retry.
            throw new SshPassPhraseNullOrEmptyException("The private key is passphrase-protected.");
        }

        byte[] cipherKey = [];
        byte[] iv = [];
        byte[] macKey = [];
        byte[]? decryptedPrivate = null;

        try
        {
            DeriveKeys(ppk, version, encrypted, passphrase, out cipherKey, out iv, out macKey);

            // Decrypt the private section (AES-256-CBC, no padding — PuTTY pads the
            // blob itself to the cipher block size).
            decryptedPrivate = encrypted
                ? DecryptCbc(ppk.PrivateBlob, cipherKey, iv)
                : ppk.PrivateBlob;

            VerifyMac(ppk, version, macKey, decryptedPrivate);

            var pem = OpenSshKeySerializer.Serialize(ppk.Algorithm, ppk.PublicBlob, decryptedPrivate, ppk.Comment);
            using var pemStream = new MemoryStream(pem);
            CryptographicOperations.ZeroMemory(pem);
            return new PrivateKeyFile(pemStream);
        }
        finally
        {
            // Security hygiene (spec §4.4.3): scrub all derived key material and the
            // plaintext private blob from memory even when parsing fails midway.
            CryptographicOperations.ZeroMemory(cipherKey);
            CryptographicOperations.ZeroMemory(iv);
            CryptographicOperations.ZeroMemory(macKey);
            if (decryptedPrivate is not null && encrypted)
            {
                CryptographicOperations.ZeroMemory(decryptedPrivate);
            }
        }
    }

    /// <summary>Derives cipher key, IV, and MAC key per PPK version (spec §4.3).</summary>
    private static void DeriveKeys(PpkFile ppk, int version, bool encrypted, string? passphrase,
        out byte[] cipherKey, out byte[] iv, out byte[] macKey)
    {
        if (!encrypted)
        {
            cipherKey = [];
            iv = [];
            // PuTTY derives the unencrypted MAC key as SHA1(label || empty passphrase)
            // for both versions — i.e. plain SHA1 of the label.
            macKey = SHA1.HashData(Encoding.ASCII.GetBytes(MacKeyLabel));
            return;
        }

        var passphraseBytes = Encoding.UTF8.GetBytes(passphrase!);

        if (version == 2)
        {
            // PPK v2 KDF: two SHA-1 rounds with big-endian counters 0 and 1.
            var k1 = Sha1WithCounter(passphraseBytes, 0);
            var k2 = Sha1WithCounter(passphraseBytes, 1);
            cipherKey = [.. k1, .. k2[..12]]; // 20 + 12 = 32 bytes
            iv = new byte[16];               // v2 always uses a zero IV
            macKey = SHA1.HashData([.. Encoding.ASCII.GetBytes(MacKeyLabel), .. passphraseBytes]);
            CryptographicOperations.ZeroMemory(k1);
            CryptographicOperations.ZeroMemory(k2);
        }
        else
        {
            // PPK v3 KDF: Argon2 over the passphrase; 80 derived bytes split into
            // 32-byte cipher key, 16-byte IV, 32-byte MAC key.
            var derived = DeriveArgon2(ppk, passphraseBytes);
            cipherKey = derived[..32];
            iv = derived[32..48];
            macKey = derived[48..80];
            CryptographicOperations.ZeroMemory(derived);
        }

        CryptographicOperations.ZeroMemory(passphraseBytes);
    }

    /// <summary>Computes SHA1(counter_be32 || passphrase) for the PPK v2 KDF.</summary>
    private static byte[] Sha1WithCounter(byte[] passphrase, uint counter)
    {
        var input = new byte[4 + passphrase.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(input, counter);
        passphrase.CopyTo(input.AsSpan(4));
        var hash = SHA1.HashData(input);
        CryptographicOperations.ZeroMemory(input);
        return hash;
    }

    /// <summary>Runs the Argon2 variant named in the PPK v3 header.</summary>
    private static byte[] DeriveArgon2(PpkFile ppk, byte[] passphraseBytes)
    {
        var salt = Convert.FromHexString(ppk.Argon2Salt!);

        // Strategy selection by KDF name; all variants share the same parameters.
        Argon2 argon2 = ppk.KeyDerivation switch
        {
            "Argon2id" => new Argon2id(passphraseBytes),
            "Argon2i" => new Argon2i(passphraseBytes),
            "Argon2d" => new Argon2d(passphraseBytes),
            _ => throw new InvalidDataException($"Unsupported PPK key derivation '{ppk.KeyDerivation}'.")
        };

        using (argon2)
        {
            argon2.Salt = salt;
            argon2.MemorySize = checked((int)ppk.Argon2Memory);
            argon2.Iterations = checked((int)ppk.Argon2Passes);
            argon2.DegreeOfParallelism = checked((int)ppk.Argon2Parallelism);
            return argon2.GetBytes(80);
        }
    }

    /// <summary>Decrypts AES-256-CBC with no padding (PuTTY pre-pads the blob).</summary>
    private static byte[] DecryptCbc(byte[] blob, byte[] key, byte[] iv)
    {
        if (blob.Length == 0 || blob.Length % 16 != 0)
        {
            throw new CryptographicException("Invalid PPK passphrase or corrupted key file.");
        }

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = iv;
        return aes.DecryptCbc(blob, iv, PaddingMode.None);
    }

    /// <summary>
    /// Verifies the PPK <c>Private-MAC</c> (HMAC-SHA-256) over the SSH-2 encoded
    /// header fields and the decrypted private blob. A mismatch means a wrong
    /// passphrase or a tampered file.
    /// </summary>
    private static void VerifyMac(PpkFile ppk, int version, byte[] macKey, byte[] decryptedPrivate)
    {
        var writer = new SshDataWriter();
        writer.WriteString(ppk.Algorithm);
        writer.WriteString(ppk.Encryption);
        writer.WriteString(ppk.Comment);
        writer.WriteString(ppk.PublicBlob);
        writer.WriteString(decryptedPrivate);

        var expected = Convert.FromHexString(ppk.PrivateMac);
        var actual = HMACSHA256.HashData(macKey, writer.ToArray());

        // Constant-time compare: MAC comparison must not leak byte positions.
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            throw new CryptographicException("Invalid PPK passphrase or corrupted key file.");
        }
    }

    /// <summary>Parsed representation of a PuTTY <c>.ppk</c> v2/v3 document.</summary>
    private sealed class PpkFile
    {
        public required string Algorithm { get; init; }
        public required string Encryption { get; init; }
        public required string Comment { get; init; }
        public required byte[] PublicBlob { get; init; }
        public required byte[] PrivateBlob { get; init; }
        public required string PrivateMac { get; init; }

        // v3-only Argon2 parameters; null for v2 or unencrypted keys.
        public string? KeyDerivation { get; init; }
        public uint Argon2Memory { get; init; }
        public uint Argon2Passes { get; init; }
        public uint Argon2Parallelism { get; init; }
        public string? Argon2Salt { get; init; }

        /// <summary>
        /// Parses the line-oriented PPK format (spec §4.2). Tolerates CRLF and LF.
        /// </summary>
        public static PpkFile Parse(string text, int version)
        {
            var lines = text.ReplaceLineEndings("\n").Split('\n');
            var index = 0;

            // Header: "PuTTY-User-Key-File-<version>: <algorithm>"
            var header = NextLine(lines, ref index);
            var colon = header.IndexOf(':');
            if (colon < 0)
            {
                throw new InvalidDataException("Malformed PPK header.");
            }

            var algorithm = header[(colon + 1)..].Trim();

            var encryption = ReadValue(lines, ref index, "Encryption");
            var comment = ReadValue(lines, ref index, "Comment");
            var publicBlob = ReadBase64Block(lines, ref index, "Public-Lines");

            string? kdf = null;
            uint memory = 0, passes = 0, parallelism = 0;
            string? salt = null;

            // v3 encrypted keys carry the Argon2 parameters between the public
            // and private sections.
            if (version == 3 && !string.Equals(encryption, "none", StringComparison.OrdinalIgnoreCase))
            {
                kdf = ReadValue(lines, ref index, "Key-Derivation");
                memory = uint.Parse(ReadValue(lines, ref index, "Argon2-Memory"));
                passes = uint.Parse(ReadValue(lines, ref index, "Argon2-Passes"));
                parallelism = uint.Parse(ReadValue(lines, ref index, "Argon2-Parallelism"));
                salt = ReadValue(lines, ref index, "Argon2-Salt");
            }

            var privateBlob = ReadBase64Block(lines, ref index, "Private-Lines");
            var mac = ReadValue(lines, ref index, "Private-MAC");

            return new PpkFile
            {
                Algorithm = algorithm,
                Encryption = encryption,
                Comment = comment,
                PublicBlob = publicBlob,
                PrivateBlob = privateBlob,
                PrivateMac = mac,
                KeyDerivation = kdf,
                Argon2Memory = memory,
                Argon2Passes = passes,
                Argon2Parallelism = parallelism,
                Argon2Salt = salt
            };
        }

        private static string NextLine(string[] lines, ref int index)
        {
            if (index >= lines.Length)
            {
                throw new InvalidDataException("Truncated PPK file.");
            }

            return lines[index++];
        }

        /// <summary>Reads a "Name: value" line, enforcing the expected field name/order.</summary>
        private static string ReadValue(string[] lines, ref int index, string name)
        {
            var line = NextLine(lines, ref index);
            if (!line.StartsWith(name + ":", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Expected PPK field '{name}' but got '{line}'.");
            }

            return line[(name.Length + 1)..].Trim();
        }

        /// <summary>Reads a "Name: N" header followed by N base64 lines and decodes them.</summary>
        private static byte[] ReadBase64Block(string[] lines, ref int index, string name)
        {
            var count = int.Parse(ReadValue(lines, ref index, name));
            var base64 = new StringBuilder();
            for (var i = 0; i < count; i++)
            {
                base64.Append(NextLine(lines, ref index).Trim());
            }

            return Convert.FromBase64String(base64.ToString());
        }
    }
}
