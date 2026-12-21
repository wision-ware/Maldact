using Maldact.Core.Data;

namespace Maldact.Core.Preprocessing;

/// <summary>
/// A step that transforms a stream of frames. Implementations may keep state between chunks, so use one instance
/// per stream.
/// </summary>
public interface IDataPreprocessor
{
    /// <summary>Number of features per input frame.</summary>
    int InputDimension { get; }

    /// <summary>Number of features per output frame.</summary>
    int OutputDimension { get; }

    /// <summary>Processes the next chunk of the stream in place.</summary>
    /// <param name="chunk">The chunk to transform.</param>
    /// <exception cref="InvalidOperationException">The chunk has already passed inference.</exception>
    void Process(PipelineChunk chunk);
}