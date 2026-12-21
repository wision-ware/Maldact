using Maldact.Backend.ML.Consolidation;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Builders;

/// <summary>Creates consolidators from their configuration.</summary>
public static class ConsolidatorBuilderExtensions
{
    /// <summary>Creates the consolidator that a configuration describes.</summary>
    /// <param name="configuration">The consolidator's parameters.</param>
    /// <param name="sessionStartTime">Time of the stream's first frame.</param>
    /// <exception cref="ArgumentException">The configuration has no class names.</exception>
    /// <exception cref="NotSupportedException">The configuration type is unknown.</exception>
    public static IResultConsolidator BuildConsolidator(
        this ConsolidatorConfiguration configuration, 
        StreamTime sessionStartTime)
    {
        if (configuration == null) 
            throw new ArgumentNullException(nameof(configuration));
            
        if (configuration.ClassNames == null || configuration.ClassNames.Length == 0)
            throw new ArgumentException("Consolidator configuration must define at least one target classification class.", nameof(configuration));

        var classes = configuration.ClassNames
            .Select(name => new ClassificationClass(name))
            .ToArray();
        
        return configuration switch
        {
            BasicConfiguration basic => 
                new ThresholdAttentionResultConsolidator(
                    configuration.FrameRateHz, 
                    sessionStartTime, 
                    classes, 
                    basic.Threshold,
                    basic.HangFrames),

            SlidingWindowConfiguration window => 
                new SlidingWindowHysteresisResultConsolidator(
                    configuration.FrameRateHz, 
                    sessionStartTime, 
                    window.WindowDuration, 
                    classes, 
                    window.ActivationDensity, 
                    window.DeactivationDensity),

            ExponentialConfiguration exp => 
                new ExponentialHysteresisResultConsolidator(
                    configuration.FrameRateHz, 
                    sessionStartTime, 
                    classes, 
                    exp.Alpha, 
                    exp.ActivationDensity, 
                    exp.DeactivationDensity),

            _ => throw new NotSupportedException($"Unknown consolidator strategy: {configuration.GetType().Name}")
        };
    }
}