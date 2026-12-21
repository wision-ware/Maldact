using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation.Tuning.Optimizers.BruteForce;

/// <summary>Grid search over threshold and hang frames of <see cref="ThresholdAttentionResultConsolidator"/>.</summary>
public sealed class ThresholdAttentionBruteForceGridOptimizer : BruteForceGridOptimizer
{
    private static readonly float[] Thresholds = [0.4f, 0.5f, 0.6f, 0.7f, 0.8f];
    
    /// <summary>Creates the optimizer.</summary>
    /// <param name="frameRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    public ThresholdAttentionBruteForceGridOptimizer(double frameRateHz, ClassificationClass[] classes) 
        : base(frameRateHz, classes) { }

    /// <inheritdoc />
    protected override IEnumerable<ITunableResultConsolidator> GenerateGrid()
    {
        return 
            from frames in FrameWindows 
            from thresh in Thresholds 
            select new ThresholdAttentionResultConsolidator(
                FrameRateHz,
                new StreamTime(TimeSpan.Zero),
                Classes,
                thresh,
                frames
            );
    }
}