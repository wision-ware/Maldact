using System.Net.Sockets;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Inference;
using Maldact.Core.Preprocessing;
using Maldact.Core.Results;
using Maldact.Core.Server;
using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.Streaming;

/// <summary>Reads frames from a data connection, runs inference on them, and saves the results.</summary>
internal class StreamingReceiver
{
    private const int ChunkSize = 64;
    
    private readonly Stream _stream;
    private readonly IInferenceEngine _engine;
    private readonly IResultRepository _resultRepository;
    private readonly int _inputDimension;
    
    private int _isRunning;

    /// <summary>Whether the receiver is processing a stream.</summary>
    public bool Running => _isRunning == 1;

    /// <summary>Creates a receiver.</summary>
    /// <param name="stream">The stream of little-endian 32-bit floats to read from.</param>
    /// <param name="engine">Runs inference on the frames.</param>
    /// <param name="resultRepository">Receives the results.</param>
    public StreamingReceiver(
        Stream stream,
        IInferenceEngine engine,
        IResultRepository resultRepository)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _resultRepository = resultRepository ?? throw new ArgumentNullException(nameof(resultRepository));
        _inputDimension = engine.InputDimension;
    }

    /// <summary>Processes the stream in chunks of 64 frames until it ends or is cancelled.</summary>
    /// <param name="ct">Stops processing. Cancellation does not throw.</param>
    /// <exception cref="InvalidOperationException">The receiver is already running.</exception>
    /// <remarks>
    /// While one chunk is in inference, the next one is read. The last chunk can be shorter, and an incomplete
    /// frame at the end is ignored.
    /// </remarks>
    public async Task RunAsync(CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
        {
            throw new InvalidOperationException("Only one stream allowed per instance!");
        }
        
        try
        {
            int bytesPerFrame = _inputDimension * sizeof(float);
            int bytesPerChunk = ChunkSize * bytesPerFrame;
            
            byte[] accumulationBuffer = new byte[128 * 1024]; 
            int bufferedBytes = 0;

            Task<ResultEntry[]>? previousInferenceTask = null;
            ResultEntry[]? previousResults = null;

            while (!ct.IsCancellationRequested)
            {
                int spaceAvailable = accumulationBuffer.Length - bufferedBytes;
                int read = await _stream.ReadAsync(accumulationBuffer.AsMemory(bufferedBytes, spaceAvailable), ct);
                
                if (read == 0) break; // end of stream
                
                bufferedBytes += read;

                while (bufferedBytes >= bytesPerChunk)
                {
                    
                    var chunk = PipelineChunk.Rent(ChunkSize, _inputDimension);
                    chunk.DecodeRawNetworkBytes(accumulationBuffer, 0, bytesPerChunk);
                    
                    if (previousInferenceTask != null)
                    {
                        previousResults = await previousInferenceTask; // await previous
                    }
                    previousInferenceTask = ProcessAndDisposeChunkAsync(chunk, ct);
                    
                    if (previousResults != null && previousResults.Length > 0)
                    {
                        await _resultRepository.SaveAsync(previousResults);
                    }
                    
                    bufferedBytes -= bytesPerChunk;
                    
                    if (bufferedBytes > 0)
                    {
                        Buffer.BlockCopy(accumulationBuffer, bytesPerChunk, accumulationBuffer, 0, bufferedBytes);
                    }
                }
            }

            if (previousInferenceTask != null)
            {
                var results = await previousInferenceTask;
                if (results != null && results.Length > 0)
                {
                    await _resultRepository.SaveAsync(results);
                }
            }

            // process the last, shorter chunk
            if (bufferedBytes >= bytesPerFrame)
            {
                int remainingFrames = bufferedBytes / bytesPerFrame;
                var finalChunk = PipelineChunk.Rent(remainingFrames, _inputDimension);
                finalChunk.DecodeRawNetworkBytes(accumulationBuffer, 0, remainingFrames * bytesPerFrame);

                var finalResults = await ProcessAndDisposeChunkAsync(finalChunk, ct);
                if (finalResults != null && finalResults.Length > 0)
                {
                    await _resultRepository.SaveAsync(finalResults);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            Interlocked.Exchange(ref _isRunning, 0);
        }
    }

    /// <summary>Runs inference on a chunk and disposes it afterwards.</summary>
    private Task<ResultEntry[]> ProcessAndDisposeChunkAsync(PipelineChunk chunk, CancellationToken ct)
    {
        var task = _engine.ClassifyAsync(chunk, ct);
        
        if (task.IsCompletedSuccessfully)
        {
            chunk.Dispose();
            return task;
        }
        
        return AwaitAndDisposeAsync(task, chunk);
    }
    
    private async Task<ResultEntry[]> AwaitAndDisposeAsync(Task<ResultEntry[]> pendingTask, PipelineChunk chunk)
    {
        try
        {
            return await pendingTask;
        }
        finally
        {
            chunk.Dispose();
        }
    }
}