using Maldact.Backend.ML.Modules;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Backend.ML.Builders;

/// <summary>Creates neural networks from their hyperparameters.</summary>
public static class TorchModuleBuilderExtensions
{
    /// <summary>Creates an untrained CNN. <see cref="CnnParameters.Stride"/> is not used.</summary>
    /// <param name="cnnParams">The hyperparameters.</param>
    /// <param name="name">Name of the Torch module.</param>
    /// <param name="inputDimension">Number of features per timestep.</param>
    /// <param name="outputDimension">Number of classes.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="ArgumentException">The channel sizes are missing.</exception>
    public static TimeSeriesCnn BuildModule(
        this CnnParameters cnnParams, 
        string name, 
        int inputDimension, 
        int outputDimension)
    {
        if (cnnParams == null) throw new ArgumentNullException(nameof(cnnParams));
        if (inputDimension <= 0) throw new ArgumentOutOfRangeException(nameof(inputDimension), "Input dimension must be positive.");
        if (outputDimension <= 0) throw new ArgumentOutOfRangeException(nameof(outputDimension), "Output dimension must be positive.");

        var channels = cnnParams.ChannelSizes 
            ?? throw new ArgumentException("CNN channel sizes must be explicitly defined.", nameof(cnnParams));

        return new TimeSeriesCnn(
            name ?? "TimeSeriesCnn",
            inputDimension,
            channels,
            cnnParams.KernelSize ?? 3,
            outputDimension
        );
    }

    /// <summary>Creates an untrained GRU network.</summary>
    /// <param name="gruParams">The hyperparameters.</param>
    /// <param name="name">Name of the Torch module.</param>
    /// <param name="inputDimension">Number of features per timestep.</param>
    /// <param name="outputDimension">Number of classes.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    public static TimeSeriesGru BuildModule(
        this GruParameters gruParams,
        string name,
        int inputDimension,
        int outputDimension)
    {
        if (gruParams == null) throw new ArgumentNullException(nameof(gruParams));
        if (inputDimension <= 0) throw new ArgumentOutOfRangeException(nameof(inputDimension), "Input dimension must be positive.");
        if (outputDimension <= 0) throw new ArgumentOutOfRangeException(nameof(outputDimension), "Output dimension must be positive.");

        return new TimeSeriesGru(
            name ?? "TimeSeriesGru",
            inputDimension,
            gruParams.HiddenSize ?? 64,
            gruParams.NumLayers,
            outputDimension,
            gruParams.Dropout
        );
    }
}