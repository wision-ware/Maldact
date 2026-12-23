using System.Runtime.InteropServices;
using FluentAssertions;
using Maldact.Client.Streaming;

namespace Maldact.Tests.ClientTests.StreamingTests;

/// <summary>Tests <see cref="FloatStreamReader"/>.</summary>
public class FloatStreamReaderTests
{
    private const int Block = FloatStreamReader.BlockLength;

    [Theory]
    [InlineData(1)] // one byte at a time
    [InlineData(3)] // values split across reads
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public async Task ReadBlocksAsync_AnyReadSize_ReturnsTheSameBlocks(int maxBytesPerRead)
    {
        float[] values = CreateValues(Block + 100);
        var reader = new FloatStreamReader(new ChunkedStream(ToBytes(values), maxBytesPerRead));

        var blocks = await ReadAllAsync(reader);

        blocks.Select(b => b.Length).Should().Equal(Block, 100);
        blocks.SelectMany(b => b).SequenceEqual(values).Should().BeTrue();
        reader.LeftoverByteCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1, 1)]
    [InlineData(Block, Block)]
    [InlineData(2 * Block, Block, Block)]
    [InlineData(2 * Block + 1, Block, Block, 1)]
    public async Task ReadBlocksAsync_OnlyTheLastBlockIsShorter(int valueCount, params int[] expectedLengths)
    {
        var blocks = await ReadAllAsync(new FloatStreamReader(new MemoryStream(ToBytes(CreateValues(valueCount)))));

        blocks.Select(b => b.Length).Should().Equal(expectedLengths);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    [InlineData(5, 2)]
    [InlineData(Block, 1)]
    public async Task ReadBlocksAsync_IncompleteLastValue_ReturnsTheOthersAndCountsTheLeftoverBytes(int valueCount, int leftover)
    {
        float[] values = CreateValues(valueCount);
        var reader = new FloatStreamReader(new ChunkedStream([.. ToBytes(values), .. new byte[leftover]], 1000));

        var blocks = await ReadAllAsync(reader);

        blocks.SelectMany(b => b).SequenceEqual(values).Should().BeTrue();
        reader.LeftoverByteCount.Should().Be(leftover);
    }

    [Fact]
    public async Task ReadAsync_ReturnsWhatIsAvailableWithoutWaitingForMore()
    {
        // each read of the stream returns 10 bytes, which is 2.5 values
        var reader = new FloatStreamReader(new ChunkedStream(ToBytes([1, 2, 3, 4, 5]), 10));
        var destination = new float[100];

        (await reader.ReadAsync(destination)).Should().Be(2);
        destination[..2].Should().Equal(1, 2);
        reader.LeftoverByteCount.Should().Be(2);

        (await reader.ReadAsync(destination)).Should().Be(3);
        destination[..3].Should().Equal(3, 4, 5);
        (await reader.ReadAsync(destination)).Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_SmallDestination_LosesNothing()
    {
        var reader = new FloatStreamReader(new MemoryStream(ToBytes([1, 2, 3])));
        var destination = new float[2];

        (await reader.ReadAsync(destination)).Should().Be(2);
        destination.Should().Equal(1, 2);
        (await reader.ReadAsync(destination)).Should().Be(1);
        destination[0].Should().Be(3);
    }

    [Fact]
    public async Task ReadAsync_EmptyDestination_Throws()
    {
        var reader = new FloatStreamReader(new MemoryStream());

        await reader.Invoking(r => r.ReadAsync(Memory<float>.Empty).AsTask()).Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ReadBlocksAsync_CancelledWhileWaitingForData_Throws()
    {
        using var cts = new CancellationTokenSource();
        var reader = new FloatStreamReader(new SilentStream());

        var reading = ReadAllAsync(reader, cts.Token);
        reading.IsCompleted.Should().BeFalse();
        await cts.CancelAsync();

        await reading.Invoking(r => r.WaitAsync(TimeSpan.FromSeconds(10))).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ReadBlocksAsync_CancelledBetweenBlocks_StopsReading()
    {
        using var cts = new CancellationTokenSource();
        var reader = new FloatStreamReader(new ChunkedStream(ToBytes(CreateValues(3 * Block)), int.MaxValue));
        int blocks = 0;

        var read = async () =>
        {
            await foreach (var _ in reader.ReadBlocksAsync(cts.Token))
            {
                blocks++;
                await cts.CancelAsync();
            }
        };

        await read.Should().ThrowAsync<OperationCanceledException>();
        blocks.Should().Be(1);
    }

    private static async Task<List<float[]>> ReadAllAsync(FloatStreamReader reader, CancellationToken ct = default)
    {
        var blocks = new List<float[]>();
        await foreach (float[] block in reader.ReadBlocksAsync(ct)) blocks.Add(block);
        return blocks;
    }

    private static float[] CreateValues(int count) => Enumerable.Range(0, count).Select(i => i * 0.37f - 5).ToArray();

    private static byte[] ToBytes(float[] values) => MemoryMarshal.AsBytes(values.AsSpan()).ToArray();

    /// <summary>Returns at most a given number of bytes per read and ignores cancellation.</summary>
    private sealed class ChunkedStream(byte[] data, int maxBytesPerRead) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span[..Math.Min(buffer.Length, maxBytesPerRead)]));
    }

    /// <summary>Never returns any data.</summary>
    private sealed class SilentStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
