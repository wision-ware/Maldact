using Maldact.Core.Data;
using Maldact.Core.Preprocessing;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Subtracts a mean from each feature and divides it by a standard deviation.</summary>
/// <remarks>The statistics are fixed, so the result does not depend on how a stream is split into chunks.</remarks>
public class ZScoreNormalizer : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }
    
    private readonly float[] _offsets;
    private readonly float[] _scales;

    /// <summary>Creates a normalizer.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="globalMeans">Mean of each feature.</param>
    /// <param name="globalStdDevs">Standard deviation of each feature.</param>
    /// <exception cref="ArgumentException">
    /// The length of an array differs from <paramref name="dimension"/>.
    /// </exception>
    public ZScoreNormalizer(int dimension, float[] globalMeans, float[] globalStdDevs)
    {
        ArgumentNullException.ThrowIfNull(globalMeans);
        ArgumentNullException.ThrowIfNull(globalStdDevs);
        if (globalMeans.Length != dimension)
            throw new ArgumentException($"Expected {dimension} values, but got {globalMeans.Length}.", nameof(globalMeans));
        if (globalStdDevs.Length != dimension)
            throw new ArgumentException($"Expected {dimension} values, but got {globalStdDevs.Length}.", nameof(globalStdDevs));

        InputDimension = OutputDimension = dimension;
        
        _offsets = globalMeans.ToArray();
        _scales = new float[dimension];
        for (int f = 0; f < dimension; f++)
        {
            float scale = 1f / globalStdDevs[f];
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
