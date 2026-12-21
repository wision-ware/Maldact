using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Common.Configuration.Extensions;

/// <summary>Computes the sample rate of a preprocessing pipeline's output.</summary>
public static class PreprocessingContractSampleRateGetterExtensions
{
    /// <summary>Gets the sample rate after all pipeline steps have run.</summary>
    /// <param name="preprocessingContract">The contract to inspect.</param>
    /// <returns>
    /// The target rate of the last resampling step, or the input rate if the pipeline does not resample, in Hz.
    /// </returns>
    /// <exception cref="InvalidOperationException">The contract has no input sample rate.</exception>
    public static double GetSampleRate(this PreprocessingContract preprocessingContract)
    {
        ArgumentNullException.ThrowIfNull(preprocessingContract);

        if (preprocessingContract.InputSampleRate == null)
            throw new InvalidOperationException("PreprocessingContract is missing the required InputSampleRate.");

        return FindLastResampling(preprocessingContract)?.TargetHz ?? preprocessingContract.InputSampleRate.Value;
    }

    /// <summary>Whether the pipeline contains a resampling step.</summary>
    /// <param name="preprocessingContract">The contract to inspect.</param>
    public static bool ChangesSampleRate(this PreprocessingContract preprocessingContract)
    {
        ArgumentNullException.ThrowIfNull(preprocessingContract);
        return FindLastResampling(preprocessingContract) is not null;
    }

    private static ResamplingOptions? FindLastResampling(PreprocessingContract preprocessingContract) =>
        preprocessingContract.Pipeline
            .LastOrDefault(s => s.Type == PreprocessingStep.PreprocessingStepType.Resampling && s.Resampling?.TargetHz != null)
            ?.Resampling;
}