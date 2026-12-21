using System.Buffers.Binary;
using Maldact.Core.Results;

namespace Maldact.Core.Streaming;

/// <summary>The header a client sends at the start of a streaming connection.</summary>
/// <remarks>
/// 32 bytes: the token (16 bytes, <see cref="Guid"/> layout), the time mode (1 byte, 0 = absolute, 1 = relative),
/// the start time in 100 ns ticks (8 bytes, little-endian), and 7 unused bytes.
/// </remarks>
public readonly struct StreamHeader
{
    private const int HeaderLength = 32;

    /// <summary>The token that the server issued for this stream.</summary>
    public Guid Token { get; }
    
    /// <summary>Time of the first frame.</summary>
    public StreamTime T0 { get; } 

    /// <summary>Creates a header.</summary>
    /// <param name="token">The token issued by the server.</param>
    /// <param name="t0">Time of the first frame.</param>
    public StreamHeader(Guid token, StreamTime t0)
    {
        Token = token;
        T0 = t0;
    }

    /// <summary>Reads a header from its binary form.</summary>
    /// <param name="bytes">At least 32 bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="bytes"/> is shorter than 32 bytes.</exception>
    /// <exception cref="InvalidOperationException">The time mode is unknown.</exception>
    public StreamHeader(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderLength)
            throw new ArgumentException($"Header must be at least {HeaderLength} bytes.");

        Token = new Guid(bytes[..16]);
        
        byte modeFlag = bytes[16];
        long ticks = BinaryPrimitives.ReadInt64LittleEndian(bytes.Slice(17, 8));

        T0 = modeFlag switch
        {
            0 => new StreamTime(new DateTime(ticks, DateTimeKind.Utc)),
            1 => new StreamTime(new TimeSpan(ticks)),
            _ => throw new InvalidOperationException($"Unknown time mode flag: {modeFlag}")
        };
    }
    
    /// <summary>Converts the header to its 32-byte binary form.</summary>
    public byte[] ToBytes()
    {
        byte[] buffer = new byte[HeaderLength];
        
        Token.TryWriteBytes(buffer.AsSpan(0, 16));
        
        if (T0.IsAbsolute)
        {
            buffer[16] = 0;
            BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(17, 8), T0.AsAbsolute().Ticks);
        }
        else
        {
            buffer[16] = 1;
            BinaryPrimitives.WriteInt64LittleEndian(buffer.AsSpan(17, 8), T0.AsRelative().Ticks);
        }
        
        return buffer;
    }
}