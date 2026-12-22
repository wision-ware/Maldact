using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Modules;

/// <summary>The output of an ML.NET tree ensemble.</summary>
public class TreePrediction
{
    /// <summary>The probability of each class, in class order. They are independent, so they need not sum to 1.</summary>
    [VectorType] 
    [ColumnName("Score")]
    public float[] Probabilities { get; set; } = [];
}