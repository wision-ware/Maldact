namespace Maldact.Core.Config.ConfigDefinitions;

using System.ComponentModel.DataAnnotations;

/// <summary>Describes a model: its algorithm, input and output sizes, windowing, and hyperparameters.</summary>
public record ModelSpecification : IValidatableObject
{
    /// <summary>The supported model families.</summary>
    public enum AlgorithmType { Gru, Cnn, TreeEnsemble }
    /// <summary>How to combine predictions for a timestep that several windows cover.</summary>
    public enum ResultOverlapTimePoolingMethod { Max, Average }
    
    /// <summary>Human-readable model name.</summary>
    [Required]
    public string? Name { get; init; }
    
    /// <summary>
    /// The model family. The matching parameter object (<see cref="Gru"/>, <see cref="Cnn"/> or <see cref="Tree"/>)
    /// must also be set.
    /// </summary>
    [Required]
    public AlgorithmType? Algorithm { get; init; }

    /// <summary>
    /// Number of features per timestep. Must equal the output dimension of the preprocessing pipeline.
    /// </summary>
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "Input dimension must be at least 1.")]
    public int? InputDimension { get; init; }

    /// <summary>Number of classes. Must equal the number of classes in the dataset.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? OutputDimension { get; init; }
    
    /// <summary>Number of timesteps the model sees at once.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? WindowSize { get; init; }
    
    /// <summary>
    /// Number of timesteps between the starts of consecutive windows. GRU and CNN inference requires it to be at
    /// most <see cref="WindowSize"/>.
    /// </summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? WindowStride { get; init; }
    
    /// <summary>How overlapping window predictions are combined. GRU and CNN models only.</summary>
    public ResultOverlapTimePoolingMethod OverlapPoolingMethod { get; init; } = ResultOverlapTimePoolingMethod.Max;

    /// <summary>Hyperparameters for <see cref="AlgorithmType.Gru"/>.</summary>
    public GruParameters? Gru { get; init; }

    /// <summary>Hyperparameters for <see cref="AlgorithmType.Cnn"/>.</summary>
    public CnnParameters? Cnn { get; init; }

    /// <summary>Hyperparameters for <see cref="AlgorithmType.TreeEnsemble"/>.</summary>
    public TreeParameters? Tree { get; init; }
    
    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Algorithm == AlgorithmType.Gru && Gru == null)
            yield return new ValidationResult("Gru parameters must be provided when Algorithm is Gru.", new[] { nameof(Gru) });

        if (Algorithm == AlgorithmType.Cnn && Cnn == null)
            yield return new ValidationResult("Cnn parameters must be provided when Algorithm is Cnn.", new[] { nameof(Cnn) });

        if (Algorithm == AlgorithmType.TreeEnsemble && Tree == null)
            yield return new ValidationResult("Tree parameters must be provided when Algorithm is TreeEnsemble.", new[] { nameof(Tree) });
    }
}

/// <summary>Hyperparameters of a GRU network.</summary>
public record GruParameters
{
    /// <summary>Size of the hidden state.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? HiddenSize { get; init; }
    
    /// <summary>Number of stacked GRU layers.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int NumLayers { get; init; }
    
    /// <summary>Dropout probability between stacked GRU layers. Has no effect with a single layer.</summary>
    [Required]
    [Range(0.0, double.MaxValue)]
    public double Dropout { get; init; }
}

/// <summary>Hyperparameters of a 1D convolutional network.</summary>
public record CnnParameters
{
    /// <summary>
    /// Output channels of each convolutional layer, in order. The array length sets the number of layers.
    /// </summary>
    [Required]
    [MinLength(1, ErrorMessage = "At least one channel size configuration must be provided.")]
    public int[]? ChannelSizes { get; init; } 
                     
    /// <summary>Kernel length, in timesteps.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? KernelSize { get; init; }
    
    /// <summary>
    /// Convolution stride. Currently ignored: every layer uses a stride of 1 so that the network outputs one
    /// prediction per timestep.
    /// </summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int Stride { get; init; }
}

/// <summary>Hyperparameters of a tree ensemble.</summary>
public record TreeParameters
{
    /// <summary>
    /// The supported ensembles. <see cref="XgBoost"/> is gradient boosting trained with LightGBM, not the XGBoost
    /// library.
    /// </summary>
    public enum TreeType { RandomForest, XgBoost }

    /// <summary>The kind of ensemble to train.</summary>
    [Required]
    public TreeType? EnsembleType { get; init; }
    
    /// <summary>Number of trees (boosting iterations for <see cref="TreeType.XgBoost"/>) per class.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int NumberOfTrees { get; init; } = 100;
    
    /// <summary>
    /// Tree size, given as a depth. It is applied as a limit of 2^MaxDepth leaves, so individual branches can grow
    /// deeper.
    /// </summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int MaxDepth { get; init; } = 6;
}