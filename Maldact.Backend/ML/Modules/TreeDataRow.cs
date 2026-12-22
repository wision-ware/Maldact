using Microsoft.ML.Data;

namespace Maldact.Backend.ML.Modules;

/// <summary>An input row for a trained ML.NET model: one flattened window.</summary>
public class TreeDataRow
{
    /// <summary>The window's values, stored as [timestep * features + feature].</summary>
    [VectorType]
    public float[] Features { get; set; } = [];

    /// <summary>Not used for prediction. Kept because models from older versions require the column.</summary>
    public uint Label { get; set; } = 0;
}