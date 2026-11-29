using System.Text;

namespace LightSshClient.Ssh;

/// <summary>
/// Minimal reader/writer for the SSH-2 wire encoding (RFC 4251 §5):
/// big-endian <c>uint32</c> length-prefixed strings and integers.
/// Used to build the PPK MAC payload and the <c>openssh-key-v1</c> container.
/// Internal helper — not part of the public SSH surface.
/// </summary>
internal sealed class SshDataWriter
{
    private readonly MemoryStream _stream = new();

    /// <summary>Writes a big-endian 32-bit unsigned integer.</summary>
    public void WriteUInt32(uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        _stream.Write(buffer);
    }

    /// <summary>Writes a length-prefixed byte string (<c>uint32 length || bytes</c>).</summary>
    public void WriteString(ReadOnlySpan<byte> value)
    {
        WriteUInt32((uint)value.Length);
        _stream.Write(value);
    }

    /// <summary>Writes a length-prefixed ASCII string (PPK headers are ASCII).</summary>
    public void WriteString(string value) => WriteString(Encoding.ASCII.GetBytes(value));

    /// <summary>Returns the accumulated bytes.</summary>
    public byte[] ToArray() => _stream.ToArray();
}

/// <summary>
/// Sequential reader over an SSH-2 wire blob; the inverse of <see cref="SshDataWriter"/>.
/// Throws <see cref="InvalidDataException"/> on truncation so corrupted key files
/// fail with a clear error instead of an index-out-of-range.
/// </summary>
internal sealed class SshDataReader(byte[] data)
{
    private int _offset;

    /// <summary>Reads a big-endian 32-bit unsigned integer.</summary>
    public uint ReadUInt32()
    {
        EnsureAvailable(4);
        var value = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(_offset, 4));
        _offset += 4;
        return value;
    }

    /// <summary>Reads a length-prefixed byte string.</summary>
    public byte[] ReadString()
    {
        var length = checked((int)ReadUInt32());
        EnsureAvailable(length);
        var value = data.AsSpan(_offset, length).ToArray();
        _offset += length;
        return value;
    }

    /// <summary>Reads a length-prefixed string decoded as ASCII.</summary>
    public string ReadAsciiString() => Encoding.ASCII.GetString(ReadString());

    private void EnsureAvailable(int count)
    {
        // Guard against corrupt length prefixes pointing past the end of the blob.
        if (count < 0 || _offset + count > data.Length)
        {
            throw new InvalidDataException("Truncated SSH key blob.");
        }
    }
}
