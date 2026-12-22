using Maldact.Core.Data;
using Maldact.Core.Preprocessing;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Scales each feature so that its lower bound maps to 0 and its upper bound to 1.</summary>
/// <remarks>Values outside the bounds are not clipped.</remarks>
public class MinMaxNormalizer : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }
    
    private readonly float[] _offsets;
    private readonly float[] _scales;

    /// <summary>Creates a normalizer.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="globalMins">Lower bound of each feature.</param>
    /// <param name="globalMaxes">Upper bound of each feature.</param>
    /// <exception cref="ArgumentException">
    /// The length of an array differs from <paramref name="dimension"/>.
    /// </exception>
    public MinMaxNormalizer(int dimension, float[] globalMins, float[] globalMaxes)
    {
        ArgumentNullException.ThrowIfNull(globalMins);
        ArgumentNullException.ThrowIfNull(globalMaxes);
        if (globalMins.Length != dimension)
            throw new ArgumentException($"Expected {dimension} values, but got {globalMins.Length}.", nameof(globalMins));
        if (globalMaxes.Length != dimension)
            throw new ArgumentException($"Expected {dimension} values, but got {globalMaxes.Length}.", nameof(globalMaxes));

        InputDimension = OutputDimension = dimension;
        
        _offsets = globalMins.ToArray();
        _scales = new float[dimension];
        for (int f = 0; f < dimension; f++)
        {
            float scale = 1f / (globalMaxes[f] - globalMins[f]);
            // a constant feature maps to 0
            _scales[f] = float.IsFinite(scale) ? scale : 0f;
        }
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        for (int t = 0; t < timeSteps; t++)
        {
            int offset = t * InputDimension;
            for (int f = 0; f < InputDimension; f++)
            {
                output[offset + f] = _scales[f] == 0f ? 0f : (input[offset + f] - _offsets[f]) * _scales[f];
            }
        }
    }
}
