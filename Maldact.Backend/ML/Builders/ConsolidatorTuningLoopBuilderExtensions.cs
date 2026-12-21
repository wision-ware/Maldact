using Maldact.Backend.ML.Consolidation.Tuning.Optimizers;
using Maldact.Backend.ML.Consolidation.Tuning.Optimizers.BruteForce;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;

namespace Maldact.Backend.ML.Builders;

/// <summary>Creates the optimizer for consolidator tuning.</summary>
public static class ConsolidatorOptimizerBuilderExtensions
{
    /// <summary>Creates an optimizer that searches all algorithms selected in the training configuration.</summary>
    /// <param name="trainingConfiguration">The configuration with the selected algorithms.</param>
    /// <param name="frameRateHz">Rate of the model's prediction frames, in Hz.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    /// <exception cref="ArgumentException">
    /// No algorithm is selected, or <paramref name="classes"/> is empty.
    /// </exception>
    public static IConsolidatorOptimizer GetOptimizer(
        this TrainingConfiguration trainingConfiguration, 
        double frameRateHz, 
        ClassificationClass[] classes)
    {
        if (trainingConfiguration == null) throw new ArgumentNullException(nameof(trainingConfiguration));
        if (classes == null || classes.Length == 0) throw new ArgumentException("At least one classification class must be provided.", nameof(classes));

        var optimizers = new List<IConsolidatorOptimizer>();
        var flags = trainingConfiguration.ConsolidationAlgorithms;

        if (flags.HasFlag(TrainingConfiguration.ConsolidationAlgorithm.BasicAttention))
        {
            optimizers.Add(new ThresholdAttentionBruteForceGridOptimizer(frameRateHz, classes));
        }

        if (flags.HasFlag(TrainingConfiguration.ConsolidationAlgorithm.ExponentialHysteresis))
        {
            optimizers.Add(new ExponentialHysteresisBruteForceGridOptimizer(frameRateHz, classes));
        }

        if (flags.HasFlag(TrainingConfiguration.ConsolidationAlgorithm.SlidingWindowHysteresis))
        {
            optimizers.Add(new SlidingWindowHysteresisBruteForceGridOptimizer(frameRateHz, classes));
        }

        if (optimizers.Count == 0)
        {
            throw new ArgumentException("Training configuration must specify at least one valid consolidation algorithm to optimize.", nameof(trainingConfiguration));
        }

        return new SequentialCompositeOptimizer(optimizers.ToArray());
    }
}