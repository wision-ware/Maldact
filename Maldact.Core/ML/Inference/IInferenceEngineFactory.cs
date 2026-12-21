using Maldact.Core.Results;

namespace Maldact.Core.ML.Inference;

/// <summary>Creates an inference engine for each new stream.</summary>
public interface IInferenceEngineFactory
{
    /// <summary>Creates an engine for a stream that starts at <paramref name="sessionStartTime"/>.</summary>
    /// <param name="sessionStartTime">Time of the stream's first frame. Result timestamps are computed from it.</param>
    IInferenceEngine Create(StreamTime sessionStartTime);
}