using FluentAssertions;
using Maldact.Backend.Server.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;

namespace Maldact.Tests.BackendTests.ServerTests.StreamingTests;

/// <summary>Tests <see cref="StreamingReceiver"/>.</summary>
public class StreamingReceiverTests
{
    private const int ReceiverChunkSize = 64; // must match StreamingReceiver.ChunkSize
    private const int MockInputDimension = 10;
    
    [Fact]
    public void Constructor_NullDependencies_ThrowsArgumentNullException()
    {
        // arrange
        using var stream = new MemoryStream();
        var engine = new StubInferenceEngine();
        var repo = new StubResultRepository();

        // act & assert
        FluentActions.Invoking(() => new StreamingReceiver(null!, engine, repo)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new StreamingReceiver(stream, null!, repo)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new StreamingReceiver(stream, engine, null!)).Should().Throw<ArgumentNullException>();
    }
    
    [Fact]
    public async Task RunAsync_ConcurrentInvocations_ThrowsInvalidOperationException()
    {
        // arrange
        using var tcs = new CancellationTokenSource();
        using var stream = new HangingStream();
        var receiver = new StreamingReceiver(stream, new StubInferenceEngine(), new StubResultRepository());

        // act: the first call keeps running, because the stream never returns data
        var backgroundTask = receiver.RunAsync(tcs.Token);

        // assert: a second call is rejected
        await FluentActions.Invoking(() => receiver.RunAsync(CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Only one stream allowed*");

        // cleanup
        await tcs.CancelAsync();
        
        try { await backgroundTask; } catch (OperationCanceledException) { }
    }
    
    [Fact]
    public async Task RunAsync_EndOfStream_TerminatesCleanly()
    {
        // arrange
        var repo = new StubResultRepository();
        var exactChunkBytes = new byte[MockInputDimension * ReceiverChunkSize * sizeof(float)];
        
        using var stream = new MemoryStream(exactChunkBytes);
        var receiver = new StreamingReceiver(stream, new StubInferenceEngine(), repo);

        // act
        await receiver.RunAsync(CancellationToken.None);

        // assert
        receiver.Running.Should().BeFalse("the loop must release its atomic lock upon clean exit.");
        repo.SavedBatches.Should().HaveCount(1, "one exact chunk was processed before the stream ended.");
    }
    
    [Fact]
    public async Task RunAsync_DecodesBytePayloadsCorrectly()
    {
        // arrange
        var engine = new StubInferenceEngine();
        var payload = GenerateDeterministicChunk();
        
        using var stream = new MemoryStream(payload);
        var receiver = new StreamingReceiver(stream, engine, new StubResultRepository());

        // act
        await receiver.RunAsync(CancellationToken.None);

        // assert
        engine.CapturedChunks.Should().HaveCount(1);
        var decodedChunk = engine.CapturedChunks[0];

        // The chunk should be exactly size: Frames * Features
        decodedChunk.Length.Should().Be(ReceiverChunkSize * MockInputDimension);
        
        decodedChunk[0].Should().Be(1.0f); // frame 0, feature 0 -> index 0
        
        // frame 1, feature 5 -> index (1 * 10) + 5 = 15
        decodedChunk[(1 * MockInputDimension) + 5].Should().Be(16.0f); 
    }
    
    [Theory]
    [InlineData(1)]
    [InlineData(1001)]
    [InlineData(1_000_000)]
    public async Task RunAsync_NetworkSplitsFrames_PassesOnEveryFrameInOrder(int bytesPerRead)
    {
        // arrange: 2 full chunks, 10 more frames, and an incomplete frame
        const int completeValues = (2 * ReceiverChunkSize + 10) * MockInputDimension;
        float[] values = Enumerable.Range(0, completeValues + 3).Select(i => (float)i).ToArray();
        byte[] payload = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, payload, 0, payload.Length);
        
        var engine = new StubInferenceEngine();
        var repo = new StubResultRepository();
        using var stream = new FragmentingStream(payload, bytesPerRead);

        // act
        await new StreamingReceiver(stream, engine, repo).RunAsync(CancellationToken.None);

        // assert
        engine.CapturedChunks.SelectMany(c => c).Should().Equal(values.Take(completeValues));
        repo.SavedBatches.Should().HaveCount(3, "the results of the last, shorter chunk must be saved too");
    }

    /// <summary>Creates one chunk of frames in which every value is different.</summary>
    private static byte[] GenerateDeterministicChunk()
    {
        var buffer = new byte[ReceiverChunkSize * MockInputDimension * sizeof(float)];
        
        for (int frame = 0; frame < ReceiverChunkSize; frame++)
        {
            for (int feature = 0; feature < MockInputDimension; feature++)
            {
                // every value is different and none is 0
                // (for example, frame 1, feature 5 = 10 + 5 + 1 = 16)
                float value = (frame * 10) + feature + 1.0f;
                var bytes = BitConverter.GetBytes(value);
                
                int offset = (frame * MockInputDimension * sizeof(float)) + (feature * sizeof(float));
                Buffer.BlockCopy(bytes, 0, buffer, offset, sizeof(float));
            }
        }

        return buffer;
    }

    /// <summary>A stream whose reads wait until they are cancelled.</summary>
    private class HangingStream : MemoryStream
    {
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            await Task.Delay(-1, cancellationToken);
            return 0;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(-1, cancellationToken);
            return 0;
        }
    }

    /// <summary>A stream that returns only a few bytes per read, like a slow network connection.</summary>
    private class FragmentingStream(byte[] data, int bytesPerRead) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, bytesPerRead)], cancellationToken);
    }

    /// <summary>Records the chunks it receives and returns one result for each.</summary>
    private class StubInferenceEngine : IInferenceEngine
    {
        public int InputDimension => MockInputDimension;
        
        public List<float[]> CapturedChunks { get; } = new();

        public Task<ResultEntry[]> ClassifyAsync(PipelineChunk chunk, CancellationToken ct = default)
        {
            // copy the data, because the chunk's buffer is reused after disposal
            CapturedChunks.Add(chunk.CurrentData.ToArray());
            
            // one result, so that the receiver saves something
            var mockEntry = new ResultEntry(
                new ClassificationClass("Test"), 
                new StreamTime(TimeSpan.Zero), 
                new StreamTime(TimeSpan.Zero), 
                new StreamTime(TimeSpan.Zero), 
                0.9f, 
                Guid.NewGuid().ToString());

            return Task.FromResult(new[] { mockEntry });
        }

        public void Dispose() { }
    }

    private class StubResultRepository : IResultRepository
    {
        public List<ResultEntry[]> SavedBatches { get; } = new();

        public Task SaveAsync(ResultEntry[] results)
        {
            SavedBatches.Add(results);
            return Task.CompletedTask;
        }

        // not used by the receiver
        public Task<ResultEntry[]> GetAsync(string[] resultIds) => throw new NotImplementedException();
        public Task<ResultEntry?> GetLatestAsync() => throw new NotImplementedException();
        public Task DeleteAsync(string[] resultIds) => throw new NotImplementedException();
        public Task<IEnumerable<ResultEntry>> QueryAsync(ResultQuery query) => throw new NotImplementedException();
        public Task QueryDeleteAsync(ResultQuery query) => throw new NotImplementedException();
        public Task ClearAsync() => throw new NotImplementedException();
        public Task<int> GetCountAsync() => throw new NotImplementedException();
    }
}