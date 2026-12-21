using Maldact.Backend.Server.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation;

/// <summary>Scores a window by the sum of its probabilities.</summary>
public struct SlidingWindowScorer : IWindowScorer
{
    private float _accumulator;

    /// <inheritdoc />
    public float CalculateScore(float incomingValue, float exitingValue)
    {
        _accumulator += incomingValue - exitingValue;
        return _accumulator;
    }
}

/// <summary>
/// Starts an event when the average probability over a sliding window reaches one threshold, and ends it when the
/// average falls to a lower one.
/// </summary>
public class SlidingWindowHysteresisResultConsolidator : ITunableResultConsolidator
{
    private readonly SlidingWindowConsolidationEngine<SlidingWindowScorer> _engine;
    
    private readonly float _activationDensity;
    private readonly float _deactivationDensity;
    private readonly double _frameRateHz;
    private readonly TimeSpan _windowDuration;
    private readonly ClassificationClass[] _classes;

    /// <summary>Creates a consolidator for one stream.</summary>
    /// <param name="sampleRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="sessionStartTime">Time of the stream's first frame.</param>
    /// <param name="windowDuration">Length of the window.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    /// <param name="activationDensity">Average probability at or above which an event starts.</param>
    /// <param name="deactivationDensity">Average probability at or below which an event ends.</param>
    public SlidingWindowHysteresisResultConsolidator(
        double sampleRateHz,
        StreamTime sessionStartTime,
        TimeSpan windowDuration,
        ClassificationClass[] classes,
        float activationDensity,
        float deactivationDensity)
    {
        _classes = classes;
        _frameRateHz = sampleRateHz;
        _windowDuration = windowDuration;
        _activationDensity = activationDensity;
        _deactivationDensity = deactivationDensity;

        var windowSizeSamples = Math.Max(1, (int)(windowDuration.TotalSeconds * sampleRateHz));
        var activationThreshold = activationDensity * windowSizeSamples;
        var deactivationThreshold = deactivationDensity * windowSizeSamples;

        _engine = new SlidingWindowConsolidationEngine<SlidingWindowScorer>(
            sampleRateHz, sessionStartTime, windowSizeSamples, classes, 
            activationThreshold, deactivationThreshold, new SlidingWindowScorer());
    }

    /// <inheritdoc />
    public void Consolidate(PipelineChunk chunk)
    {
        var results = _engine.Consolidate(chunk.CurrentData);
        chunk.TransitionToConsolidated(results);
    }

    /// <inheritdoc />
    public ConsolidatorConfiguration GetConsolidatorConfiguration() => new SlidingWindowConfiguration
    {
        WindowDuration = _windowDuration,
        ActivationDensity = _activationDensity,
        DeactivationDensity = _deactivationDensity,
        ClassNames = _classes.Select(x => x.ClassName).ToArray(),
        FrameRateHz = _frameRateHz
    };
}