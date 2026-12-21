using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Applies a function to every timestep.</summary>
public class Rescaler : IDataPreprocessor
{
    /// <summary>Transforms one timestep in place.</summary>
    /// <param name="frame">The features of the timestep.</param>
    public delegate void VectorOperation(Span<float> frame);

    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }
    
    private readonly VectorOperation _vectorizedRescalingFunction;

    /// <summary>Creates a rescaler.</summary>
    /// <param name="dimension">Number of features per timestep.</param>
    /// <param name="vectorizedRescalingFunction">The function to apply.</param>
    public Rescaler(int dimension, VectorOperation vectorizedRescalingFunction)
    {
        ArgumentNullException.ThrowIfNull(vectorizedRescalingFunction);
        
        InputDimension = OutputDimension = dimension;
        _vectorizedRescalingFunction = vectorizedRescalingFunction;
    }
    
    /// <inheritdoc />
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        // the function works in place and the output starts uninitialized
        input.CopyTo(output);

        for (int t = 0; t < timeSteps; t++)
        {
            Span<float> frame = output.Slice(t * InputDimension, InputDimension);
            _vectorizedRescalingFunction(frame);
        }
    }
}