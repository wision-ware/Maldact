using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Modules;

/// <summary>An input row for ML.NET: one flattened window and its label.</summary>
public class TreeDataRow
{
    /// <summary>The window's values, stored as [timestep * features + feature].</summary>
    [VectorType]
    public float[] Features { get; set; } = [];

    /// <summary>Index of the window's class. Not used for prediction.</summary>
    public uint Label { get; set; } = 0;
}