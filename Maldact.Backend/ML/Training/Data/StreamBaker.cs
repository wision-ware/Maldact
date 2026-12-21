using System.Buffers;
using System.Runtime.InteropServices;
using Maldact.Core.Data;
using Maldact.Core.Preprocessing;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Runs recordings through a preprocessing pipeline and saves the results.</summary>
public class StreamBaker
{
    private readonly PipelineFactory _buildPipeline;
    private const int BufferSize = 4096;

    /// <summary>
    /// Creates a new preprocessing pipeline. Pipelines are stateful, so each recording needs its own.
    /// </summary>
    /// <returns>The pipeline and the sample rate of its input. The sample rate is not used.</returns>
    public delegate (IDataPreprocessor pipeline, float sampleRate) PipelineFactory();

    /// <summary>Creates a baker.</summary>
    /// <param name="pipelineFactory">Creates the pipeline for each recording.</param>
    public StreamBaker(PipelineFactory pipelineFactory)
    {
        ArgumentNullException.ThrowIfNull(pipelineFactory);
        _buildPipeline = pipelineFactory;
    }

    /// <summary>Preprocesses one recording in chunks of up to 4096 frames.</summary>
    /// <param name="rawFilePath">The recording to read.</param>
    /// <param name="bakedFilePath">The file to write. Overwritten if it exists.</param>
    /// <param name="inputFeatureDim">Number of features per frame in the recording.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="inputFeatureDim"/> is not positive.</exception>
    /// <remarks>An incomplete frame at the end of the recording is ignored.</remarks>
    public async Task BakeStreamAsync(string rawFilePath, string bakedFilePath, int inputFeatureDim)
    {
        if (inputFeatureDim <= 0) throw new ArgumentOutOfRangeException(nameof(inputFeatureDim));

        await using var reader = new FileStream(rawFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true);
        await using var writer = new FileStream(bakedFilePath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
        
        var (pipeline, _) = _buildPipeline();

        int bytesPerFrame = inputFeatureDim * sizeof(float);
        
        byte[] readBuffer = ArrayPool<byte>.Shared.Rent(BufferSize * bytesPerFrame);
        
        try
        {
            int remnantBytes = 0;
            int bytesRead;

            // append to the incomplete frame left over from the previous read
            while ((bytesRead = await reader.ReadAsync(readBuffer.AsMemory(remnantBytes))) > 0)
            {
                int totalBytes = remnantBytes + bytesRead;
                int framesInChunk = totalBytes / bytesPerFrame;
                int validBytesToProcess = framesInChunk * bytesPerFrame;
                
                remnantBytes = totalBytes - validBytesToProcess;

                if (framesInChunk == 0) continue;

                using (var chunk = PipelineChunk.Rent(framesInChunk, inputFeatureDim))
                {
                    chunk.DecodeRawNetworkBytes(readBuffer, 0, validBytesToProcess);
                    
                    pipeline.Process(chunk);
                    
                    ReadOnlySpan<float> processedFloats = chunk.CurrentData;
                    if (processedFloats.Length > 0)
                    {
                        int bytesToWrite = processedFloats.Length * sizeof(float);
                        byte[] writeBuffer = ArrayPool<byte>.Shared.Rent(bytesToWrite);
                        
                        try
                        {
                            MemoryMarshal.Cast<float, byte>(processedFloats).CopyTo(writeBuffer);
                            await writer.WriteAsync(writeBuffer.AsMemory(0, bytesToWrite));
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(writeBuffer);
                        }
                    }
                }

                if (remnantBytes > 0)
                {
                    readBuffer.AsSpan(validBytesToProcess, remnantBytes).CopyTo(readBuffer.AsSpan(0, remnantBytes));
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(readBuffer);
        }
    }
}