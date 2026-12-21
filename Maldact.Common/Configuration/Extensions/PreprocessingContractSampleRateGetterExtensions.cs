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

        var lastResampling = preprocessingContract.Pipeline
            .LastOrDefault(s => s.Type == PreprocessingStep.PreprocessingStepType.Resampling && s.Resampling?.TargetHz != null);

        return lastResampling?.Resampling?.TargetHz ?? preprocessingContract.InputSampleRate.Value;
    }
}