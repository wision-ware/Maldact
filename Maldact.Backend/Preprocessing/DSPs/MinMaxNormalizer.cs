using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Scales each feature so that its minimum maps to 0 and its maximum to 1.</summary>
/// <remarks>
/// Bounds that are not given are computed separately for each chunk, so the result depends on the chunk size.
/// Chunks are larger when preprocessing a dataset than when streaming, so prefer fixed bounds. Values outside fixed
/// bounds are not clipped.
/// </remarks>
public class MinMaxNormalizer : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }
    
    private readonly float[]? _globalMins;
    private readonly float[]? _globalMaxes;

    /// <summary>Creates a normalizer.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="globalMins">
    /// Minimum of each feature, or <see langword="null"/> to use the minimum of each chunk.
    /// </param>
    /// <param name="globalMaxes">
    /// Maximum of each feature, or <see langword="null"/> to use the maximum of each chunk.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The length of a bounds array differs from <paramref name="dimension"/>.
    /// </exception>
    public MinMaxNormalizer(int dimension, float[]? globalMins = null, float[]? globalMaxes = null)
    {
        InputDimension = OutputDimension = dimension;
        
        if (globalMins is not null) 
            if (globalMins.Length != dimension) throw new ArgumentException(
                $"Argument parity mismatch: {nameof(dimension)} does not match {nameof(globalMins)} length!");
        
        if (globalMaxes is not null) 
            if (globalMaxes.Length != dimension) throw new ArgumentException(
                $"Argument parity mismatch: {nameof(dimension)} does not match {nameof(globalMaxes)} length!");
        
        _globalMins = globalMins;
        _globalMaxes = globalMaxes;
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        float[] mins = new float[InputDimension];
        float[] inverseRanges = new float[InputDimension];

        for (int f = 0; f < InputDimension; f++)
        {
            float min = _globalMins?[f] ?? CalculateChunkMin(input, f, timeSteps);
            float max = _globalMaxes?[f] ?? CalculateChunkMax(input, f, timeSteps);
            float range = max - min;
            
            mins[f] = min;
            // a constant feature maps to 0
            inverseRanges[f] = range == 0f ? 0f : 1f / range; 
        }

        for (int t = 0; t < timeSteps; t++)
        {
            int offset = t * InputDimension;
            for (int f = 0; f < InputDimension; f++)
            {
                if (inverseRanges[f] == 0f) 
                {
                    output[offset + f] = 0f;
                }
                else 
                {
                    output[offset + f] = (input[offset + f] - mins[f]) * inverseRanges[f];
                }
            }
        }
    }

    private float CalculateChunkMin(ReadOnlySpan<float> input, int featureIdx, int timeSteps)
    {
        float min = float.MaxValue;
        for (int t = 0; t < timeSteps; t++) 
        {
            float val = input[t * InputDimension + featureIdx];
            if (val < min) min = val;
        }
        return min;
    }

    private float CalculateChunkMax(ReadOnlySpan<float> input, int featureIdx, int timeSteps)
    {
        float max = float.MinValue;
        for (int t = 0; t < timeSteps; t++) 
        {
            float val = input[t * InputDimension + featureIdx];
            if (val > max) max = val;
        }
        return max;
    }
}