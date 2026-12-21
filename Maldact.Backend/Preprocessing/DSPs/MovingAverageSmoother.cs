using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Replaces each value with the average of the last few values of the same feature.</summary>
/// <remarks>Until the window is full, the average covers only the values seen so far.</remarks>
public class MovingAverageSmoother : IDataPreprocessor
{
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }

    private readonly int _windowSize;
    
    // the last windowSize frames, stored as [frame * features + feature]
    private readonly float[] _history;
    private readonly double[] _sums;
    
    private int _head;
    private int _count;

    /// <summary>Creates a smoother.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="windowSize">Number of timesteps to average.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="windowSize"/> is not positive.</exception>
    public MovingAverageSmoother(int dimension, int windowSize)
    {
        if (windowSize <= 0) 
            throw new ArgumentOutOfRangeException(nameof(windowSize), "Window size must be greater than zero.");

        InputDimension = OutputDimension = dimension;
        _windowSize = windowSize;

        _history = new float[_windowSize * InputDimension];
        _sums = new double[InputDimension];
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
            
            bool isFull = _count == _windowSize;
            int currentDivisor = isFull ? _windowSize : _count + 1;
            double inverseDivisor = 1.0 / currentDivisor;

            for (int f = 0; f < InputDimension; f++)
            {
                float val = input[offset + f];

                if (isFull)
                {
                    _sums[f] -= _history[_head * InputDimension + f];
                }

                _history[_head * InputDimension + f] = val;
                _sums[f] += val;
                
                output[offset + f] = (float)(_sums[f] * inverseDivisor);
            }

            _head = (_head + 1) % _windowSize;
            if (!isFull) _count++;
        }
    }
}