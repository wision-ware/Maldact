namespace Maldact.Core.ML.Training;

/// <summary>A batch of model input, stored as a flat array plus its tensor shape.</summary>
public record FormattedBatch
{
    /// <summary>A batch with no data.</summary>
    public static FormattedBatch Empty { get; } = new FormattedBatch
    {
        FlattenedFeatures = [],
        FeatureShape = []
    };

    /// <summary>The feature values, with the last dimension varying fastest.</summary>
    public required float[] FlattenedFeatures { get; init; }
    
    /// <summary>The tensor shape, for example [batch, timesteps, features].</summary>
    public required long[] FeatureShape { get; init; }
}