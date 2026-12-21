using Maldact.Backend.Server.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation;

/// <summary>Scores a window with an exponential moving average.</summary>
public struct ExponentialScorer : IWindowScorer
{
    private readonly float _alpha;
    private float _accumulator;
    
    /// <summary>Creates a scorer.</summary>
    /// <param name="alpha">Weight of the newest frame, from 0 to 1.</param>
    public ExponentialScorer(float alpha)
    {
        _alpha = alpha;
        _accumulator = 0f;
    }

    /// <inheritdoc />
    public float CalculateScore(float incomingValue, float exitingValue) 
    {
        // the average decays by itself, so the frame leaving the window doesn't matter
        _accumulator = (incomingValue * _alpha) + (_accumulator * (1f - _alpha));
        return _accumulator;
    }
}

/// <summary>
/// Starts an event when the exponential moving average of a class reaches one threshold, and ends it when the
/// average falls to a lower one.
/// </summary>
/// <remarks>
/// Event boundaries are delayed by the average's effective window, 2 / alpha - 1 frames, to make up for the time
/// the average takes to react.
/// </remarks>
public class ExponentialHysteresisResultConsolidator : ITunableResultConsolidator
{
    private readonly SlidingWindowConsolidationEngine<ExponentialScorer> _engine;
    
    private readonly float _activation;
    private readonly float _deactivation;
    private readonly float _alpha;
    private readonly double _frameRateHz;
    private readonly ClassificationClass[] _classes;

    /// <summary>Creates a consolidator for one stream.</summary>
    /// <param name="frameRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="sessionStartTime">Time of the stream's first frame.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    /// <param name="alpha">Weight of the newest frame, from 0 to 1.</param>
    /// <param name="activationThreshold">Average at or above which an event starts.</param>
    /// <param name="deactivationThreshold">Average at or below which an event ends.</param>
    public ExponentialHysteresisResultConsolidator(
        double frameRateHz, 
        StreamTime sessionStartTime, 
        ClassificationClass[] classes, 
        float alpha, 
        float activationThreshold, 
        float deactivationThreshold)
    {
        _classes = classes;
        _alpha = alpha;
        _activation = activationThreshold;
        _deactivation = deactivationThreshold;
        _frameRateHz = frameRateHz;

        var effectiveWindowSize = (2.0 / alpha) - 1.0;
        var windowSizeSamples = Math.Max(1, (int)Math.Round(effectiveWindowSize));

        _engine = new SlidingWindowConsolidationEngine<ExponentialScorer>(
            frameRateHz, sessionStartTime, windowSizeSamples, classes, 
            activationThreshold, deactivationThreshold, new ExponentialScorer(alpha));
    }

    /// <inheritdoc />
    public void Consolidate(PipelineChunk chunk)
    {
        var results = _engine.Consolidate(chunk.CurrentData);
        chunk.TransitionToConsolidated(results);
    }

    /// <inheritdoc />
    public ConsolidatorConfiguration GetConsolidatorConfiguration() => new ExponentialConfiguration
    {
        ActivationDensity = _activation,
        DeactivationDensity = _deactivation,
        ClassNames = _classes.Select(x => x.ClassName).ToArray(),
        Alpha = _alpha,
        FrameRateHz = _frameRateHz
    };
}