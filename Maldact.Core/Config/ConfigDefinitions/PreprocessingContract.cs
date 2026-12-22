namespace Maldact.Core.Config.ConfigDefinitions;

using System.ComponentModel.DataAnnotations;


/// <summary>
/// Describes the preprocessing pipeline that turns raw data into model input. The same contract is used for
/// training and for live inference.
/// </summary>
public record PreprocessingContract
{
    /// <summary>The processing steps, in the order they run.</summary>
    [Required]
    public List<PreprocessingStep> Pipeline { get; init; } = new();
    
    /// <summary>
    /// Reshaping applied after the last step. Its target dimension is the pipeline's output dimension.
    /// </summary>
    [Required]
    public ReshapingOptions? FinalReshaping { get; init; }
    
    /// <summary>Number of features per timestep in the raw data.</summary>
    [Required]
    public int? InputDimension { get; init; }
    
    /// <summary>Sample rate of the raw data, in Hz.</summary>
    [Required]
    public double? InputSampleRate { get; init; }
}

/// <summary>
/// One step of the pipeline. <see cref="Type"/> selects the operation, and the matching options object must be set.
/// </summary>
public record PreprocessingStep : IValidatableObject
{
    /// <summary>The available operations.</summary>
    public enum PreprocessingStepType
    {
        Imputation,     
        Smoothing,      
        Resampling,     
        Reshaping,
        Rescaling,
        Normalization,  
        FourierTransform
    }
    
    /// <summary>The operation this step performs.</summary>
    [Required]
    public PreprocessingStepType? Type { get; init; }
    
    /// <summary>Options for <see cref="PreprocessingStepType.Imputation"/>.</summary>
    public ImputationOptions? Imputation { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.Smoothing"/>.</summary>
    public SmoothingOptions? Smoothing { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.Resampling"/>.</summary>
    public ResamplingOptions? Resampling { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.Normalization"/>.</summary>
    public NormalizationOptions? Normalization { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.FourierTransform"/>.</summary>
    public FftOptions? Fft { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.Reshaping"/>.</summary>
    public ReshapingOptions? Reshaping { get; init; }
    /// <summary>Options for <see cref="PreprocessingStepType.Rescaling"/>.</summary>
    public RescalingOptions? Rescaling { get; init; }

    /// <summary>Checks that the options object for <see cref="Type"/> is set.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Type == PreprocessingStepType.Imputation && Imputation == null)
            yield return new ValidationResult("Imputation options required.", new[] { nameof(Imputation) });
        
        if (Type == PreprocessingStepType.Smoothing && Smoothing == null)
            yield return new ValidationResult("Smoothing options required.", new[] { nameof(Smoothing) });
        
        if (Type == PreprocessingStepType.Resampling && Resampling == null)
            yield return new ValidationResult("Resampling options required.", new[] { nameof(Resampling) });
            
        if (Type == PreprocessingStepType.Normalization && Normalization == null)
            yield return new ValidationResult("Normalization options required.", new[] { nameof(Normalization) });
            
        if (Type == PreprocessingStepType.FourierTransform && Fft == null)
            yield return new ValidationResult("FFT options required.", new[] { nameof(Fft) });

        if (Type == PreprocessingStepType.Reshaping && Reshaping == null)
            yield return new ValidationResult("Reshaping options required.", new[] { nameof(Reshaping) });

        if (Type == PreprocessingStepType.Rescaling && Rescaling == null)
            yield return new ValidationResult("Rescaling options required.", new[] { nameof(Rescaling) });
    }
}

/// <summary>Options for replacing NaN and infinite values.</summary>
public record ImputationOptions
{
    /// <summary>How to replace an invalid value: with the feature's last valid value, or with zero.</summary>
    public enum ImputationMethod { ForwardFill, ZeroFill }
    
    /// <summary>The replacement strategy.</summary>
    [Required]
    public ImputationMethod? Method { get; init; }
}

/// <summary>Options for smoothing out high-frequency noise.</summary>
public record SmoothingOptions
{
    /// <summary>The available smoothing filters.</summary>
    public enum SmoothingMethod { MovingAverage, ExponentialSmoothing }
    
    /// <summary>The filter to use.</summary>
    [Required]
    public SmoothingMethod? Method { get; init; }
    
    /// <summary>
    /// Window length in timesteps. For exponential smoothing it only sets the default <see cref="Gamma"/>.
    /// </summary>
    [Required]
    [Range(2, int.MaxValue)] 
    public int? WindowSize { get; init; }

    /// <summary>
    /// Weight of the newest sample in exponential smoothing, from 0 to 1. Higher values smooth less. Defaults to 2
    /// / (<see cref="WindowSize"/> + 1).
    /// </summary>
    [Range(0.0001, 1)] 
    public float? Gamma { get; init; } = null;
}

/// <summary>Options for changing the sample rate.</summary>
public record ResamplingOptions
{
    /// <summary>How to combine the samples that fall into one output sample when downsampling.</summary>
    public enum AggregationFunction { Mean, Min, Max, First, Last }
    
    /// <summary>The output sample rate, in Hz.</summary>
    [Required]
    public double? TargetHz { get; init; }
    
    /// <summary>The aggregation used when downsampling. Upsampling always interpolates linearly.</summary>
    public AggregationFunction AggregationFunctionUsed { get; init; } = AggregationFunction.Mean; 
}

/// <summary>Options for normalizing feature values.</summary>
/// <remarks>
/// A statistic left as <see langword="null"/> is computed separately for every chunk and feature. Chunk sizes
/// differ between dataset processing and live streaming, so set the statistics explicitly whenever you know them.
/// Values set here apply to all features.
/// </remarks>
public record NormalizationOptions
{
    /// <summary>The available normalizations.</summary>
    public enum NormalizationMethod { MinMax, ZScore }
    
    /// <summary>The normalization to apply.</summary>
    [Required]
    public NormalizationMethod? Method { get; init; }
    
    /// <summary>Value mapped to 0 by min-max scaling, for all features.</summary>
    public float? MinBound { get; init; } = null;
    /// <summary>
    /// Value mapped to 1 by min-max scaling, for all features. Values outside the bounds are not clipped.
    /// </summary>
    public float? MaxBound { get; init; } = null;
    
    /// <summary>Standard deviation used by z-score scaling, for all features.</summary>
    public float? StdDev { get; init; } = null;
    /// <summary>Mean used by z-score scaling, for all features.</summary>
    public float? Mean { get; init; } = null;

    /// <summary>Like <see cref="MinBound"/>, with one value per feature. Takes precedence over it.</summary>
    /// <remarks>
    /// Statistics that are missing from a contract are computed from the training recordings when a dataset is
    /// processed, and stored in these per-feature properties.
    /// </remarks>
    public float[]? FeatureMins { get; init; }
    /// <summary>Like <see cref="MaxBound"/>, with one value per feature. Takes precedence over it.</summary>
    public float[]? FeatureMaxes { get; init; }
    /// <summary>Like <see cref="StdDev"/>, with one value per feature. Takes precedence over it.</summary>
    public float[]? FeatureStdDevs { get; init; }
    /// <summary>Like <see cref="Mean"/>, with one value per feature. Takes precedence over it.</summary>
    public float[]? FeatureMeans { get; init; }
}

/// <summary>Options for extracting frequency features with a sliding FFT.</summary>
public record FftOptions
{
    /// <summary>Length of the FFT window, in timesteps. Output is zero until the first window has filled.</summary>
    [Required]
    [Range(2, int.MaxValue)]
    public int? WindowSize { get; init; }

    /// <summary>
    /// Number of frequency bins to keep per feature, starting from the lowest (DC). Must not exceed
    /// <see cref="WindowSize"/>.
    /// </summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? NumberOfFrequenciesToKeep { get; init; }
    
    /// <summary>
    /// Whether to output phase angles as well as magnitudes, which doubles the number of output features.
    /// </summary>
    public bool IncludePhase { get; init; } = false;
}

/// <summary>Options for changing the number of features per timestep.</summary>
public record ReshapingOptions
{
    /// <summary>
    /// How to reach the target dimension: interpolate between features, fail on a mismatch, or cut off extra
    /// features and pad missing ones with zeros.
    /// </summary>
    public enum ReshapeMethod { Interpolation, Strict, TruncateOrZeroFill }
    
    /// <summary>The reshaping strategy.</summary>
    [Required]
    public ReshapeMethod? Method { get; init; }
    
    /// <summary>The number of features per timestep to produce.</summary>
    [Required]
    public int? TargetDimension { get; init; }
}

/// <summary>Options for applying a function to every value.</summary>
public record RescalingOptions
{
    /// <summary>
    /// The available functions: x * <see cref="Multiplier"/> + <see cref="Offset"/>, sign(x) * ln(1 + abs(x)), and
    /// e^x.
    /// </summary>
    public enum RescalingMethod { Linear, Logarithmic, Exponential }
    
    /// <summary>The function to apply.</summary>
    [Required]
    public RescalingMethod? Method { get; init; }

    /// <summary>Factor used by linear rescaling.</summary>
    public float Multiplier { get; init; } = 1.0f;
    
    /// <summary>Offset added by linear rescaling.</summary>
    public float Offset { get; init; } = 0.0f;
}