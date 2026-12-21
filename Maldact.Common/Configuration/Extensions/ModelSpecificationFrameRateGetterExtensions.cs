using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Common.Configuration.Extensions;

/// <summary>Computes how many prediction frames per second a model emits.</summary>
public static class ModelSpecificationFrameRateGetterExtensions
{
    /// <summary>Gets the rate of the model's prediction frames.</summary>
    /// <param name="modelSpecification">The model to inspect.</param>
    /// <param name="sampleRate">Sample rate of the preprocessed input, in Hz.</param>
    /// <returns>
    /// <paramref name="sampleRate"/> for GRU and CNN models, which predict every timestep;
    /// <paramref name="sampleRate"/> divided by the window stride for tree ensembles, which predict once per
    /// window.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The algorithm is missing, or a tree ensemble has no positive window stride.
    /// </exception>
    public static double GetFrameRate(this ModelSpecification modelSpecification, double sampleRate)
    {
        ArgumentNullException.ThrowIfNull(modelSpecification);

        if (modelSpecification.Algorithm == null)
            throw new InvalidOperationException("Algorithm type is required to calculate FrameRate.");

        return modelSpecification.Algorithm switch
        {
            ModelSpecification.AlgorithmType.TreeEnsemble => CalculateTreeEnsembleFrameRate(modelSpecification, sampleRate),
            _ => sampleRate
        };
    }

    private static double CalculateTreeEnsembleFrameRate(ModelSpecification modelSpecification, double sampleRate)
    {
        var stride = modelSpecification.WindowStride;
        if (stride is null or <= 0)
            throw new InvalidOperationException("WindowStride must be defined and greater than zero for TreeEnsemble models.");

        return sampleRate / stride.Value;
    }
}