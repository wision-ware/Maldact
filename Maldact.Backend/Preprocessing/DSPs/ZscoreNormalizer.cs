using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Shifts and scales each feature to a mean of 0 and a standard deviation of 1.</summary>
/// <remarks>
/// Statistics that are not given are computed separately for each chunk, so the result depends on the chunk size.
/// Chunks are larger when preprocessing a dataset than when streaming, so prefer fixed values.
/// </remarks>
public class ZScoreNormalizer : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }
    
    private readonly float[]? _globalMeans;
    private readonly float[]? _globalStdDevs;

    /// <summary>Creates a normalizer.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="globalMeans">Mean of each feature, or <see langword="null"/> to use the mean of each chunk.</param>
    /// <param name="globalStdDevs">
    /// Standard deviation of each feature, or <see langword="null"/> to use that of each chunk.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The length of an array differs from <paramref name="dimension"/>.
    /// </exception>
    public ZScoreNormalizer(int dimension, float[]? globalMeans = null, float[]? globalStdDevs = null)
    {
        InputDimension = OutputDimension = dimension;
        
        if (globalMeans is not null) 
            if (globalMeans.Length != dimension) throw new ArgumentException(
                $"Argument parity mismatch: {nameof(dimension)} does not match {nameof(globalMeans)} length!");
        
        if (globalStdDevs is not null) 
            if (globalStdDevs.Length != dimension) throw new ArgumentException(
                $"Argument parity mismatch: {nameof(dimension)} does not match {nameof(globalStdDevs)} length!");
        
        _globalMeans = globalMeans;
        _globalStdDevs = globalStdDevs;
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        float[] means = new float[InputDimension];
        float[] invStdDevs = new float[InputDimension];

        for (int f = 0; f < InputDimension; f++)
        {
            float mean = _globalMeans?[f] ?? CalculateChunkMean(input, f, timeSteps);
            float stdDev = _globalStdDevs?[f] ?? CalculateChunkStdDev(input, f, timeSteps, mean);
            
            means[f] = mean;
            // a constant feature maps to 0
            invStdDevs[f] = stdDev == 0f ? 0f : 1f / stdDev;
        }

        for (int t = 0; t < timeSteps; t++)
        {
            int offset = t * InputDimension;
            for (int f = 0; f < InputDimension; f++)
            {
                if (invStdDevs[f] == 0f)
                {
                    output[offset + f] = 0f;
                }
                else
                {
                    output[offset + f] = (input[offset + f] - means[f]) * invStdDevs[f];
                }
            }
        }
    }
    
    private float CalculateChunkMean(ReadOnlySpan<float> input, int featureIdx, int timeSteps)
    {
        float sum = 0f;
        for (int t = 0; t < timeSteps; t++)
        {
            sum += input[t * InputDimension + featureIdx];
        }
        return sum / timeSteps;
    }
    
    private float CalculateChunkStdDev(ReadOnlySpan<float> input, int featureIdx, int timeSteps, float mean)
    {
        float sqSum = 0f;
        for (int t = 0; t < timeSteps; t++)
        {
            float diff = input[t * InputDimension + featureIdx] - mean;
            sqSum += diff * diff;
        }
        return MathF.Sqrt(sqSum / timeSteps);
    }
}