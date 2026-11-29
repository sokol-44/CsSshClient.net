using System.Security.Cryptography;
using System.Text;

namespace LightSshClient.Ssh;

/// <summary>
/// Serializes a decrypted PuTTY key into the unencrypted OpenSSH
/// <c>openssh-key-v1</c> container (PROTOCOL.key format) so SSH.NET's
/// <see cref="Renci.SshNet.PrivateKeyFile"/> can consume it.
/// Only the algorithms PuTTY emits are supported: ssh-rsa, ssh-ed25519,
/// and ecdsa-sha2-nistp256/384/521.
/// </summary>
internal static class OpenSshKeySerializer
{
    private const string Magic = "openssh-key-v1\0";

    /// <summary>
    /// Builds a PEM-armored <c>openssh-key-v1</c> file from the SSH public blob and
    /// the decrypted PuTTY private blob (both in SSH-2 wire format).
    /// </summary>
    /// <param name="algorithm">SSH key algorithm name from the PPK header.</param>
    /// <param name="publicBlob">SSH-2 encoded public key.</param>
    /// <param name="privateBlob">Decrypted PuTTY private section (algorithm-specific).</param>
    /// <param name="comment">Key comment, stored in the OpenSSH container.</param>
    public static byte[] Serialize(string algorithm, byte[] publicBlob, byte[] privateBlob, string comment)
    {
        var privateSection = BuildPrivateSection(algorithm, publicBlob, privateBlob, comment);

        // Outer container: magic || ciphername || kdfname || kdfoptions ||
        // number-of-keys || publickey || private-section. All length-prefixed.
        var container = new SshDataWriter();
        container.WriteString(Encoding.ASCII.GetBytes(Magic));
        container.WriteString("none");   // ciphername: unencrypted
        container.WriteString("none");   // kdfname: none
        container.WriteString([]);       // kdfoptions: empty string
        container.WriteUInt32(1);        // exactly one key
        container.WriteString(publicBlob);
        container.WriteString(privateSection);

        return ArmorPem(container.ToArray());
    }

    /// <summary>
    /// Builds the inner private section: checkint pair, algorithm-specific fields,
    /// comment, and 1..n padding. The repeated random checkint lets parsers detect
    /// a wrong passphrase on encrypted keys (here it is format compliance only).
    /// </summary>
    private static byte[] BuildPrivateSection(string algorithm, byte[] publicBlob, byte[] privateBlob, string comment)
    {
        var checkInt = RandomNumberGenerator.GetInt32(int.MaxValue);
        var section = new SshDataWriter();
        section.WriteUInt32((uint)checkInt);
        section.WriteUInt32((uint)checkInt); // must repeat identically
        section.WriteString(algorithm);

        var reader = new SshDataReader(privateBlob);

        // Each algorithm stores its private material differently in PPK vs OpenSSH;
        // translate field-by-field. Public components come from the public blob.
        switch (algorithm)
        {
            case "ssh-rsa":
                WriteRsa(section, publicBlob, reader);
                break;
            case "ssh-ed25519":
                WriteEd25519(section, publicBlob, reader);
                break;
            case "ecdsa-sha2-nistp256":
            case "ecdsa-sha2-nistp384":
            case "ecdsa-sha2-nistp521":
                WriteEcdsa(section, algorithm, publicBlob, reader);
                break;
            default:
                throw new InvalidDataException($"Unsupported PPK key algorithm '{algorithm}'.");
        }

        section.WriteString(comment);

        // Pad to the 8-byte block size required by the OpenSSH container
        // (cipher is "none" but the format still mandates the 1,2,3... pattern).
        // Padding bytes are appended raw, not length-prefixed.
        var bytes = section.ToArray();
        var padLength = (8 - (bytes.Length % 8)) % 8;
        var padded = new byte[bytes.Length + padLength];
        bytes.CopyTo(padded, 0);
        for (var i = 0; i < padLength; i++)
        {
            padded[bytes.Length + i] = (byte)(i + 1);
        }

        return padded;
    }

    /// <summary>
    /// RSA: OpenSSH order is n, e, d, iqmp, p, q. PuTTY stores d, p, q, iqmp;
    /// n and e come from the public blob.
    /// </summary>
    private static void WriteRsa(SshDataWriter section, byte[] publicBlob, SshDataReader reader)
    {
        var pub = new SshDataReader(publicBlob);
        pub.ReadAsciiString();          // "ssh-rsa"
        var e = pub.ReadString();       // public exponent
        var n = pub.ReadString();       // modulus

        var d = reader.ReadString();    // private exponent
        var p = reader.ReadString();    // prime 1
        var q = reader.ReadString();    // prime 2
        var iqmp = reader.ReadString(); // q^-1 mod p

        section.WriteString(n);
        section.WriteString(e);
        section.WriteString(d);
        section.WriteString(iqmp);
        section.WriteString(p);
        section.WriteString(q);
    }

    /// <summary>
    /// Ed25519: OpenSSH stores public (32 bytes) then private (64 bytes = seed||public).
    /// PuTTY stores only the 32-byte seed, so the 64-byte form is reconstructed.
    /// </summary>
    private static void WriteEd25519(SshDataWriter section, byte[] publicBlob, SshDataReader reader)
    {
        var pub = new SshDataReader(publicBlob);
        pub.ReadAsciiString();          // "ssh-ed25519"
        var publicBytes = pub.ReadString();

        var seed = reader.ReadString();
        if (seed.Length != 32 || publicBytes.Length != 32)
        {
            throw new InvalidDataException("Malformed Ed25519 key material.");
        }

        section.WriteString(publicBytes);
        section.WriteString([.. seed, .. publicBytes]);
    }

    /// <summary>
    /// ECDSA: OpenSSH order is curve name, public point Q, private scalar d.
    /// PuTTY stores only d; curve and Q come from the public blob.
    /// </summary>
    private static void WriteEcdsa(SshDataWriter section, string algorithm, byte[] publicBlob, SshDataReader reader)
    {
        var pub = new SshDataReader(publicBlob);
        pub.ReadAsciiString();              // algorithm name
        var curve = pub.ReadAsciiString();  // e.g. "nistp256"
        var point = pub.ReadString();       // uncompressed EC point

        var d = reader.ReadString();

        section.WriteString(curve);
        section.WriteString(point);
        section.WriteString(d);
    }

    /// <summary>Wraps the binary container in OpenSSH PEM armor (70-column base64).</summary>
    private static byte[] ArmorPem(byte[] container)
    {
        var base64 = Convert.ToBase64String(container);
        var builder = new StringBuilder();
        builder.AppendLine("-----BEGIN OPENSSH PRIVATE KEY-----");
        for (var i = 0; i < base64.Length; i += 70)
        {
            builder.AppendLine(base64.Substring(i, Math.Min(70, base64.Length - i)));
        }

        builder.AppendLine("-----END OPENSSH PRIVATE KEY-----");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }
}
