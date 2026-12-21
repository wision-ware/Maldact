namespace Maldact.Core.ML.Training;

/// <summary>A batch of model input together with its training targets.</summary>
public record FormattedLabeledBatch : FormattedBatch
{
    /// <summary>A batch with no data.</summary>
    public new static FormattedLabeledBatch Empty { get; } = new FormattedLabeledBatch
    {
        FlattenedFeatures = [],
        FeatureShape = [],
        FlattenedTargets = [],
        TargetShape = []
    };

    /// <summary>The target values: 1 where a class is present, 0 elsewhere.</summary>
    public required float[] FlattenedTargets { get; init; }
    
    /// <summary>The tensor shape of the targets.</summary>
    public required long[] TargetShape { get; init; }
}