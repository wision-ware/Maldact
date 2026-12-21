using Maldact.Core.Data;

namespace Maldact.Core.ML.Inference;

/// <summary>
/// Runs a model on preprocessed frames. Buffers frames between calls until a full window is available.
/// </summary>
public interface IRawInferenceEngine : IDisposable
{
    /// <summary>
    /// Replaces the chunk's contents with class probabilities and moves it to <see cref="ChunkState.Inferred"/>.
    /// </summary>
    /// <param name="chunk">A chunk of preprocessed frames.</param>
    /// <exception cref="InvalidOperationException">The chunk has already passed inference.</exception>
    /// <remarks>The number of output frames depends on how many windows the chunk completes, and may be zero.</remarks>
    void Classify(PipelineChunk chunk);
}