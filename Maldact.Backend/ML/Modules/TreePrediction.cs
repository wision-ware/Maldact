using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Modules;

/// <summary>The output of an ML.NET tree ensemble.</summary>
public class TreePrediction
{
    /// <summary>The score of each class, in class order.</summary>
    [VectorType] 
    [ColumnName("Score")]
    public float[] Probabilities { get; set; } = [];
}