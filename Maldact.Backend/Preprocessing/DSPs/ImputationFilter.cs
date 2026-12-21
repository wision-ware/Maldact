using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Replaces NaN and infinite values.</summary>
public class ImputationFilter : IDataPreprocessor
{
    /// <summary>How to replace invalid values.</summary>
    public enum ImputationMethod 
    { 
        /// <summary>Replace with 0.</summary>
        ZeroFill, 
        
        /// <summary>Replace with the feature's last valid value, or 0 if there is none yet.</summary>
        ForwardFill 
    }

    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }

    private readonly ImputationMethod _method;
    private readonly float[]? _lastKnownValues;

    /// <summary>Creates a filter.</summary>
    /// <param name="method">How to replace invalid values.</param>
    /// <param name="dimension">Number of features per timestep.</param>
    public ImputationFilter(ImputationMethod method, int dimension)
    {
        _method = method;
        InputDimension = OutputDimension = dimension;

        if (_method == ImputationMethod.ForwardFill)
        {
            _lastKnownValues = new float[InputDimension];
            Array.Fill(_lastKnownValues, 0f); 
        }
    }

    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        if (_method == ImputationMethod.ForwardFill)
        {
            for (int t = 0; t < timeSteps; t++)
            {
                int offset = t * InputDimension;
                for (int f = 0; f < InputDimension; f++)
                {
                    float val = input[offset + f];
                    
                    if (float.IsNaN(val) || float.IsInfinity(val))
                    {
                        output[offset + f] = _lastKnownValues![f];
                    }
                    else
                    {
                        output[offset + f] = val;
                        _lastKnownValues![f] = val;
                    }
                }
            }
        }
        else 
        {
            for (int i = 0; i < input.Length; i++)
            {
                float val = input[i];
                output[i] = float.IsNaN(val) || float.IsInfinity(val) ? 0f : val;
            }
        }
    }
}