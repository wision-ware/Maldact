using System.Buffers;
using Maldact.Core.Results;
using Microsoft.Extensions.ObjectPool;

namespace Maldact.Core.Data;

/// <summary>The stages a <see cref="PipelineChunk"/> passes through, in order.</summary>
public enum ChunkState
{
    Initial,
    Preprocessing,
    Inferred,
    Consolidated,
    Disposed
}

/// <summary>Carries a block of frames through preprocessing, inference, and consolidation.</summary>
/// <remarks>
/// The data lives in a buffer rented from <see cref="ArrayPool{T}"/>, stored row by row as [frame * features +
/// feature]. Each stage writes into a newly rented buffer and returns the previous one, so spans obtained earlier
/// become invalid. Dispose the chunk to return the buffer. Not thread-safe.
/// </remarks>
public sealed class PipelineChunk : IDisposable
{
    private float[] _activeBuffer;
    private int _activeLength;
    private ResultEntry[] _finalResults;
    
    private static readonly ObjectPool<PipelineChunk> _chunkPool = 
        new DefaultObjectPool<PipelineChunk>(new DefaultPooledObjectPolicy<PipelineChunk>());

    /// <summary>The stage the chunk has reached.</summary>
    public ChunkState State { get; private set; }

    /// <summary>The current contents: raw frames, then preprocessed frames, then class probabilities.</summary>
    /// <exception cref="ObjectDisposedException">The chunk has been disposed.</exception>
    public ReadOnlySpan<float> CurrentData => 
        State != ChunkState.Disposed 
            ? _activeBuffer.AsSpan(0, _activeLength) 
            : throw new ObjectDisposedException(nameof(PipelineChunk));

    /// <summary>Creates an empty chunk for the object pool. Use <see cref="Rent"/> instead.</summary>
    public PipelineChunk() { }
    
    /// <summary>Prepares a pooled chunk for reuse and rents a buffer for it. The buffer is not cleared.</summary>
    /// <param name="frames">Number of frames.</param>
    /// <param name="featureDim">Number of features per frame.</param>
    public void Initialize(int frames, int featureDim)
    {
        if (frames <= 0) throw new ArgumentOutOfRangeException(nameof(frames));
        if (featureDim <= 0) throw new ArgumentOutOfRangeException(nameof(featureDim));

        _activeLength = frames * featureDim;
        _activeBuffer = ArrayPool<float>.Shared.Rent(_activeLength);
        State = ChunkState.Initial;
        _finalResults = null;
    }

    /// <summary>
    /// Gets a chunk from the pool with room for the given number of frames. The contents are undefined until
    /// written.
    /// </summary>
    /// <param name="frames">Number of frames.</param>
    /// <param name="featureDim">Number of features per frame.</param>
    public static PipelineChunk Rent(int frames, int featureDim)
    {
        var chunk = _chunkPool.Get();
        chunk.Initialize(frames, featureDim);
        return chunk;
    }

    /// <summary>Creates a chunk by copying a jagged array.</summary>
    /// <param name="jaggedInput">The frames, indexed as [frame][feature].</param>
    /// <param name="featureDim">Number of features per frame.</param>
    public PipelineChunk(float[][] jaggedInput, int featureDim)
    {
        if (jaggedInput == null) throw new ArgumentNullException(nameof(jaggedInput));

        int requiredLength = jaggedInput.Length * featureDim;
        _activeBuffer = ArrayPool<float>.Shared.Rent(requiredLength);
        _activeLength = requiredLength;
        
        for (int i = 0; i < jaggedInput.Length; i++)
        {
            Array.Copy(jaggedInput[i], 0, _activeBuffer, i * featureDim, featureDim);
        }
        
        State = ChunkState.Initial;
    }

    /// <summary>Fills the chunk from raw 32-bit floats in the machine's byte order.</summary>
    /// <param name="sourceBuffer">The buffer to read from.</param>
    /// <param name="sourceOffset">Index of the first byte to read.</param>
    /// <param name="bytesToDecode">Number of bytes to read.</param>
    /// <exception cref="InvalidOperationException">The chunk has already been processed.</exception>
    public void DecodeRawNetworkBytes(byte[] sourceBuffer, int sourceOffset, int bytesToDecode)
    {
        if (State != ChunkState.Initial) throw new InvalidOperationException("Can only decode into an uninitialized initial chunk.");
        if (sourceBuffer == null) throw new ArgumentNullException(nameof(sourceBuffer));
        
        Buffer.BlockCopy(sourceBuffer, sourceOffset, _activeBuffer, 0, bytesToDecode);
    }

    /// <summary>Starts a preprocessing step and gives it a new buffer to write to.</summary>
    /// <param name="requiredLength">Number of values the step will write.</param>
    /// <returns>The new buffer. Its contents are undefined, so the step must write or clear every value.</returns>
    /// <exception cref="ObjectDisposedException">The chunk has been disposed.</exception>
    /// <exception cref="InvalidOperationException">The chunk has already passed inference.</exception>
    /// <remarks>
    /// A span read from <see cref="CurrentData"/> before this call points to the returned buffer, and stays
    /// readable only until the pool hands that buffer to someone else.
    /// </remarks>
    public Span<float> AdvancePreprocessingStep(int requiredLength)
    {
        if (State == ChunkState.Disposed) throw new ObjectDisposedException(nameof(PipelineChunk));
        if (State >= ChunkState.Inferred) throw new InvalidOperationException("Cannot preprocess after inference.");
        
        State = ChunkState.Preprocessing;
        return AdvanceBuffer(requiredLength);
    }

    /// <summary>
    /// Moves the chunk to <see cref="ChunkState.Inferred"/> and provides the buffer for the model's output.
    /// </summary>
    /// <param name="requiredLength">Number of probabilities the model will write.</param>
    /// <returns>The output buffer, with undefined contents.</returns>
    /// <exception cref="ObjectDisposedException">The chunk has been disposed.</exception>
    /// <exception cref="InvalidOperationException">The chunk has already passed inference.</exception>
    public Span<float> TransitionToInference(int requiredLength)
    {
        if (State == ChunkState.Disposed) throw new ObjectDisposedException(nameof(PipelineChunk));
        if (State >= ChunkState.Inferred) throw new InvalidOperationException("Chunk has already been inferred.");

        State = ChunkState.Inferred;
        return AdvanceBuffer(requiredLength);
    }

    /// <summary>
    /// Moves the chunk to <see cref="ChunkState.Consolidated"/>, stores the results, and returns the data buffer to
    /// the pool.
    /// </summary>
    /// <param name="results">The detected events.</param>
    /// <exception cref="InvalidOperationException">
    /// The chunk is not in the <see cref="ChunkState.Inferred"/> state.
    /// </exception>
    public void TransitionToConsolidated(ResultEntry[] results)
    {
        if (State != ChunkState.Inferred) throw new InvalidOperationException("Can only consolidate inferred chunks.");

        State = ChunkState.Consolidated;
        _finalResults = results ?? throw new ArgumentNullException(nameof(results));

        if (_activeBuffer != null)
        {
            ArrayPool<float>.Shared.Return(_activeBuffer);
            _activeBuffer = null;
        }
    }

    /// <summary>Gets the results stored by <see cref="TransitionToConsolidated"/>.</summary>
    /// <exception cref="InvalidOperationException">
    /// The chunk is not in the <see cref="ChunkState.Consolidated"/> state.
    /// </exception>
    public ResultEntry[] YieldFinal()
    {
        if (State != ChunkState.Consolidated) throw new InvalidOperationException("Chunk is not fully consolidated.");
        return _finalResults;
    }

    /// <summary>Rents a new buffer and returns the old one to the pool.</summary>
    private Span<float> AdvanceBuffer(int requiredLength)
    {
        float[] nextBuffer = ArrayPool<float>.Shared.Rent(requiredLength);

        if (_activeBuffer != null)
        {
            ArrayPool<float>.Shared.Return(_activeBuffer);
        }

        _activeBuffer = nextBuffer;
        _activeLength = requiredLength;

        return _activeBuffer.AsSpan(0, _activeLength);
    }
    
    /// <summary>
    /// Fills a new chunk with previously computed probabilities and moves it straight to
    /// <see cref="ChunkState.Inferred"/>. Lets consolidator tuning replay predictions without running the model
    /// again.
    /// </summary>
    /// <param name="sourceBuffer">The buffer to read from.</param>
    /// <param name="sourceOffset">Index of the first byte to read.</param>
    /// <param name="bytesToDecode">Number of bytes to read.</param>
    /// <exception cref="InvalidOperationException">The chunk has already been processed.</exception>
    public void LoadInferredStateFromBytes(byte[] sourceBuffer, int sourceOffset, int bytesToDecode)
    {
        if (State != ChunkState.Initial) throw new InvalidOperationException("Can only load inferred state into an uninitialized chunk.");
        if (sourceBuffer == null) throw new ArgumentNullException(nameof(sourceBuffer));
            
        State = ChunkState.Inferred;
        Buffer.BlockCopy(sourceBuffer, sourceOffset, _activeBuffer, 0, bytesToDecode);
    }

    /// <summary>
    /// Returns the data buffer and the chunk itself to their pools. Safe to call in any state, but the chunk must
    /// not be used afterwards.
    /// </summary>
    public void Dispose()
    {
        if (State == ChunkState.Disposed)
            return;
        
        if (_activeBuffer != null)
        {
            ArrayPool<float>.Shared.Return(_activeBuffer);
            _activeBuffer = null;
        }
        
        State = ChunkState.Disposed;
        _chunkPool.Return(this);
    }
}