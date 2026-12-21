namespace Maldact.Core.ML.Consolidation.Tuning;

/// <summary>A consolidator that can report its own parameters, so that tuning can save the best candidate.</summary>
public interface ITunableResultConsolidator : IResultConsolidator
{
    /// <summary>Gets the parameters needed to rebuild this consolidator.</summary>
    ConsolidatorConfiguration GetConsolidatorConfiguration();
}