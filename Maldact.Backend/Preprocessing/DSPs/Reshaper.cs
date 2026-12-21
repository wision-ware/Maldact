using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Preprocessing.DSPs;

/// <summary>Changes the number of features per timestep.</summary>
public class Reshaper : IDataPreprocessor
{
    /// <summary>How to map the input features to the output features.</summary>
    public enum ReshapeMethod 
    { 
        /// <summary>
        /// Interpolates linearly between neighboring features. Reducing to a single feature keeps the first one.
        /// </summary>
        Interpolation, 
        
        /// <summary>Fails if the number of features would change.</summary>
        Strict, 
        
        /// <summary>Drops surplus features, or fills missing ones with 0.</summary>
        TruncateOrZeroFill 
    }

    private readonly ReshapeMethod _method;

    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }

    // the two source features and the weight of the second one, for each output feature
    private readonly int[]? _leftIndices;
    private readonly int[]? _rightIndices;
    private readonly float[]? _weights;

    /// <summary>Creates a reshaper.</summary>
    /// <param name="inputDimension">Number of features per timestep in the input.</param>
    /// <param name="targetDimension">Number of features per timestep in the output.</param>
    /// <param name="method">How to map the features.</param>
    public Reshaper(int inputDimension, int targetDimension, ReshapeMethod method)
    {
        _method = method;
        InputDimension = inputDimension;
        OutputDimension = targetDimension;

        if (_method == ReshapeMethod.Interpolation && InputDimension != OutputDimension)
        {
            _leftIndices = new int[OutputDimension];
            _rightIndices = new int[OutputDimension];
            _weights = new float[OutputDimension];

            if (OutputDimension == 1 || InputDimension == 1) return;

            float ratio = (float)(InputDimension - 1) / (OutputDimension - 1);

            for (int j = 0; j < OutputDimension; j++)
            {
                float sourceContinuousIndex = j * ratio;
                _leftIndices[j] = (int)MathF.Floor(sourceContinuousIndex);
                _rightIndices[j] = Math.Min(_leftIndices[j] + 1, InputDimension - 1);
                _weights[j] = sourceContinuousIndex - _leftIndices[j];
            }
        }
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The method is <see cref="ReshapeMethod.Strict"/> and the dimensions differ.
    /// </exception>
    public void Process(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        if (input.Length == 0) return;

        if (InputDimension == OutputDimension) return;

        if (_method == ReshapeMethod.Strict)
        {
            throw new InvalidOperationException(
                $"Strict reshape failed. Expected dimension {OutputDimension}, but received {InputDimension}.");
        }

        int timeSteps = input.Length / InputDimension;
        Span<float> output = chunk.AdvancePreprocessingStep(timeSteps * OutputDimension);

        if (_method == ReshapeMethod.TruncateOrZeroFill)
        {
            int copyLength = Math.Min(InputDimension, OutputDimension);
            output.Clear();

            for (int t = 0; t < timeSteps; t++)
            {
                ReadOnlySpan<float> sourceSlice = input.Slice(t * InputDimension, copyLength);
                Span<float> targetSlice = output.Slice(t * OutputDimension, copyLength);
                sourceSlice.CopyTo(targetSlice);
            }
        }
        else if (_method == ReshapeMethod.Interpolation)
        {
            for (int t = 0; t < timeSteps; t++)
            {
                ReadOnlySpan<float> sourceSlice = input.Slice(t * InputDimension, InputDimension);
                Span<float> targetSlice = output.Slice(t * OutputDimension, OutputDimension);
                ApplyPrecomputedInterpolation(sourceSlice, targetSlice);
            }
        }
    }

    private void ApplyPrecomputedInterpolation(ReadOnlySpan<float> source, Span<float> target)
    {
        if (OutputDimension == 1)
        {
            target[0] = source[0];
            return;
        }
        
        if (InputDimension == 1)
        {
            target.Fill(source[0]);
            return;
        }

        for (int j = 0; j < OutputDimension; j++)
        {
            target[j] = source[_leftIndices![j]] + 
                       (source[_rightIndices![j]] - source[_leftIndices[j]]) * _weights![j];
        }
    }
}