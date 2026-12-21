using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Smooths each feature with an exponential moving average.</summary>
public class ExponentialSmoother : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }

    private readonly float _gamma;
    private readonly float _oneMinusGamma;

    private readonly float[] _previousSmoothed;
    private bool _isInitialized = false;

    /// <summary>Creates a smoother.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="windowSize">
    /// Effective window in timesteps. Sets the weight to 2 / (windowSize + 1) if <paramref name="gamma"/> is
    /// <see langword="null"/>.
    /// </param>
    /// <param name="gamma">Weight of the newest value, from 0 to 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="gamma"/> is outside 0 to 1.</exception>
    public ExponentialSmoother(int dimension, int windowSize, float? gamma = null)
    {
        if (gamma is < 0f or > 1f)
            throw new ArgumentOutOfRangeException(nameof(gamma), "gamma must be between 0 and 1");

        InputDimension = OutputDimension = dimension;
        
        _gamma = gamma ?? 2f / (windowSize + 1f);
        _oneMinusGamma = 1f - _gamma;

        _previousSmoothed = new float[InputDimension];
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        int startIndex = 0;

        // the first frame passes through unchanged
        if (!_isInitialized)
        {
            for (int f = 0; f < InputDimension; f++)
            {
                float val = input[f];
                output[f] = val;
                _previousSmoothed[f] = val;
            }
            _isInitialized = true;
            startIndex = 1;
        }

        for (int t = startIndex; t < timeSteps; t++)
        {
            int offset = t * InputDimension;
            for (int f = 0; f < InputDimension; f++)
            {
                float val = input[offset + f];
                float smoothedValue = (_gamma * val) + (_oneMinusGamma * _previousSmoothed[f]);
                
                output[offset + f] = smoothedValue;
                _previousSmoothed[f] = smoothedValue;
            }
        }
    }
}