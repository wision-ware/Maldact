using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation.Tuning.Optimizers.BruteForce;

/// <summary>
/// Grid search over window length and thresholds of <see cref="SlidingWindowHysteresisResultConsolidator"/>.
/// </summary>
public sealed class SlidingWindowHysteresisBruteForceGridOptimizer : BruteForceGridOptimizer
{
    private static readonly float[] Activations = [0.5f, 0.6f, 0.7f, 0.8f];
    private static readonly float[] Deactivations = [0.1f, 0.2f, 0.3f, 0.4f];

    /// <summary>Creates the optimizer.</summary>
    /// <param name="frameRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    public SlidingWindowHysteresisBruteForceGridOptimizer(double frameRateHz, ClassificationClass[] classes) 
        : base(frameRateHz, classes) { }
    
    /// <inheritdoc />
    protected override IEnumerable<ITunableResultConsolidator> GenerateGrid()
    {
        return 
            from frames in FrameWindows 
            from act in Activations 
            from deact in Deactivations 
            where !(deact >= act) 
            let windowDuration = TimeSpan.FromSeconds(frames / FrameRateHz) 
            select new SlidingWindowHysteresisResultConsolidator(
                FrameRateHz, 
                new StreamTime(TimeSpan.Zero), 
                windowDuration, 
                Classes, 
                act, 
                deact
            );
    }
}