namespace Maldact.Core.ML.Consolidation.Tuning;

/// <summary>Proposes consolidators to evaluate during tuning.</summary>
public interface IConsolidatorOptimizer
{
    /// <summary>Gets the next candidate.</summary>
    /// <param name="score">Score of the previous candidate, or <see langword="null"/> on the first call.</param>
    /// <returns>The next candidate, or <see langword="null"/> when the search is finished.</returns>
    ITunableResultConsolidator? SuggestNext(float? score);
}