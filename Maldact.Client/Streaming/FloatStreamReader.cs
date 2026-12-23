using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Maldact.Client.Streaming;

/// <summary>Reads 32-bit floats from a stream of bytes, whatever sizes the bytes arrive in.</summary>
/// <param name="stream">The stream to read. Not disposed by the reader.</param>
public sealed class FloatStreamReader(Stream stream)
{
    /// <summary>Number of values in a full block, which is 64 KiB.</summary>
    public const int BlockLength = 64 * 1024 / sizeof(float);

    private readonly byte[] _buffer = new byte[BlockLength * sizeof(float)];

    /// <summary>
    /// Number of bytes that were read but don't form a complete value yet. Not 0 at the end of the stream if its
    /// length isn't a multiple of 4.
    /// </summary>
    public int LeftoverByteCount { get; private set; }

    /// <summary>Reads the values that are available, and waits only if there is no complete one.</summary>
    /// <param name="destination">Receives the values. Must not be empty.</param>
    /// <param name="ct">Cancels reading.</param>
    /// <returns>The number of values read, or 0 at the end of the stream.</returns>
    public async ValueTask<int> ReadAsync(Memory<float> destination, CancellationToken ct = default)
    {
        if (destination.IsEmpty) throw new ArgumentException("The destination is empty.", nameof(destination));

        int capacity = Math.Min(destination.Length * sizeof(float), _buffer.Length);
        while (LeftoverByteCount < sizeof(float))
        {
            ct.ThrowIfCancellationRequested();
            int read = await stream.ReadAsync(_buffer.AsMemory(LeftoverByteCount, capacity - LeftoverByteCount), ct);
            if (read == 0) return 0;
            LeftoverByteCount += read;
        }

        int count = LeftoverByteCount / sizeof(float);
        int byteCount = count * sizeof(float);
        MemoryMarshal.Cast<byte, float>(_buffer.AsSpan(0, byteCount)).CopyTo(destination.Span);

        // keep the start of a value that hasn't arrived completely
        _buffer.AsSpan(byteCount, LeftoverByteCount - byteCount).CopyTo(_buffer);
        LeftoverByteCount -= byteCount;
        return count;
    }

    /// <summary>
    /// Reads the rest of the stream in blocks of <see cref="BlockLength"/> values. Only the last one can be shorter.
    /// </summary>
    /// <param name="ct">Cancels reading.</param>
    /// <returns>The blocks. Each one is a new array.</returns>
    public async IAsyncEnumerable<float[]> ReadBlocksAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        while (true)
        {
            var block = new float[BlockLength];
            int count = 0;
            while (count < BlockLength)
            {
                int read = await ReadAsync(block.AsMemory(count), ct);
                if (read == 0)
                {
                    if (count > 0) yield return block[..count];
                    yield break;
                }
                count += read;
            }

            yield return block;
        }
    }
}
