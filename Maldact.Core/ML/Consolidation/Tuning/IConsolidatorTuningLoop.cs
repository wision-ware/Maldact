using Maldact.Core.Data;
using Maldact.Core.ML.Inference;

namespace Maldact.Core.ML.Consolidation.Tuning;

/// <summary>Finds the consolidator parameters that best reproduce the labeled events.</summary>
public interface IConsolidatorTuningLoop
{
    /// <summary>Evaluates the optimizer's candidates and returns the best one.</summary>
    /// <param name="dataLoader">The labeled data to score against.</param>
    /// <param name="optimizer">Supplies the candidates.</param>
    /// <param name="progress">Receives a report after each candidate.</param>
    /// <param name="token">Cancels the search.</param>
    /// <returns>The configuration with the highest score.</returns>
    Task<ConsolidatorConfiguration> RunAsync(
        IRawContinuousLabeledDataLoader dataLoader, 
        IConsolidatorOptimizer optimizer,
        IProgress<TuningMetrics>? progress = null,
        CancellationToken token = default);
}