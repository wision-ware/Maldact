using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Modules;

/// <summary>A training row for ML.NET: one flattened window and its yes/no label for a single class.</summary>
public class TreeTrainingRow
{
    /// <summary>The window's values, stored as [timestep * features + feature].</summary>
    [VectorType]
    public float[] Features { get; set; } = [];

    /// <summary>Whether an event of the class overlaps the window.</summary>
    public bool Label { get; set; }
}
