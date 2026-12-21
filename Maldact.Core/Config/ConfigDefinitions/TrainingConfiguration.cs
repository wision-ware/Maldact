namespace Maldact.Core.Config.ConfigDefinitions;

using System.ComponentModel.DataAnnotations;

/// <summary>Settings of a training run: the training loop, hardware, and consolidator tuning.</summary>
public record TrainingConfiguration
{
    /// <summary>The device to train on.</summary>
    public enum DeviceType { Cpu, Cuda }

    /// <summary>The consolidation algorithms that tuning can choose from. Combine flags to try several.</summary>
    [Flags]
    public enum ConsolidationAlgorithm
    {
        None = 0,
        BasicAttention = 1 << 0,          // 1
        ExponentialHysteresis = 1 << 1,   // 2
        SlidingWindowHysteresis = 1 << 2, // 4
        
        All = BasicAttention | ExponentialHysteresis | SlidingWindowHysteresis 
    }
    
    /// <summary>
    /// The algorithms to try during tuning. At least one is required, so <see cref="ConsolidationAlgorithm.None"/>
    /// makes training fail.
    /// </summary>
    public ConsolidationAlgorithm ConsolidationAlgorithms { get; init; } = ConsolidationAlgorithm.All;
    
    /// <summary>
    /// Maximum number of consolidator candidates to evaluate. The full search has 185: 25 for
    /// <see cref="ConsolidationAlgorithm.BasicAttention"/> and 80 for each of the other two.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int MaxTuningCycles { get; init; } = int.MaxValue;
    
    /// <summary>
    /// Seed for reproducible runs. If <see langword="null"/>, runs are not reproducible. Setting it makes batch
    /// loading sequential, which is slower. The tree trainer does not receive it yet.
    /// </summary>
    public int? RandomSeed { get; init; }
    
    /// <summary>
    /// The training device. Falls back to the CPU if CUDA is unavailable. Tree ensembles always train on the CPU.
    /// </summary>
    public DeviceType? Device { get; init; } = DeviceType.Cpu;
    
    /// <summary>Maximum number of epochs. Tree ensembles ignore it.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? MaxEpochs { get; init; }

    /// <summary>Number of windows per batch.</summary>
    [Required]
    [Range(1, int.MaxValue)]
    public int? BatchSize { get; init; }
    
    /// <summary>
    /// Number of randomly sampled batches per epoch. Although nullable, it must be set: training fails without it.
    /// For tree ensembles, this times <see cref="BatchSize"/> is the size of the training set.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int? BatchesPerEpoch { get; init; }

    /// <summary>Learning rate of the Adam optimizer. Tree ensembles ignore it.</summary>
    [Range(0.000001, 1.0, ErrorMessage = "Learning rate must be a small positive decimal.")]
    public double? LearningRate { get; init; } = 0.001;
    
    /// <summary>
    /// Number of epochs without a better validation loss after which training stops. Tree ensembles ignore it.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int? Patience { get; init; } = 10;
}