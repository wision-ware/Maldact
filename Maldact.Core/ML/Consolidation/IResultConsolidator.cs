using Maldact.Core.Data;
using Maldact.Core.Results;

namespace Maldact.Core.ML.Consolidation;

/// <summary>
/// Turns per-frame class probabilities into events with a start and an end. Keeps state between chunks, so an event
/// can span several of them.
/// </summary>
public interface IResultConsolidator
{
    /// <summary>Processes the next chunk of probabilities and stores the events that ended in it.</summary>
    /// <param name="chunk">
    /// A chunk in the <see cref="ChunkState.Inferred"/> state. It is moved to
    /// <see cref="ChunkState.Consolidated"/>.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// The chunk is not in the <see cref="ChunkState.Inferred"/> state.
    /// </exception>
    void Consolidate(PipelineChunk chunk);
}