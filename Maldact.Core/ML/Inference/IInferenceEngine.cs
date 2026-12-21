using Maldact.Core.Data;
using Maldact.Core.Results;

namespace Maldact.Core.ML.Inference;

/// <summary>
/// Detects events in one data stream: preprocesses it, runs the model, and consolidates the output. Keeps state
/// between chunks, so use one instance per stream.
/// </summary>
public interface IInferenceEngine : IDisposable
{
    /// <summary>Number of features per frame of raw input.</summary>
    int InputDimension { get; }

    /// <summary>Processes the next chunk of the stream. Chunks must be passed in order, one at a time.</summary>
    /// <param name="chunk">A chunk of raw frames. The caller remains responsible for disposing it.</param>
    /// <param name="ct">Cancels processing between stages.</param>
    /// <returns>The events that ended in this chunk.</returns>
    Task<ResultEntry[]> ClassifyAsync(PipelineChunk chunk, CancellationToken ct = default);
}