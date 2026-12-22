using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Common.Configuration.Extensions;

/// <summary>Finds normalization steps whose bounds or statistics are not known yet.</summary>
public static class NormalizationStatisticsExtensions
{
    /// <summary>Whether a value that the normalization method needs is missing.</summary>
    /// <param name="options">The options to inspect.</param>
    public static bool NeedsStatistics(this NormalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.Method switch
        {
            NormalizationOptions.NormalizationMethod.MinMax =>
                (options.FeatureMins is null && options.MinBound is null) ||
                (options.FeatureMaxes is null && options.MaxBound is null),
            NormalizationOptions.NormalizationMethod.ZScore =>
                (options.FeatureMeans is null && options.Mean is null) ||
                (options.FeatureStdDevs is null && options.StdDev is null),
            _ => false
        };
    }

    /// <summary>Whether any normalization step of a contract misses a value.</summary>
    /// <param name="contract">The contract to inspect.</param>
    public static bool NeedsStatistics(this PreprocessingContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        return contract.Pipeline.Any(s =>
            s.Type == PreprocessingStep.PreprocessingStepType.Normalization && s.Normalization?.NeedsStatistics() == true);
    }
}
