using Maldact.Core.Data;
using Maldact.Core.Preprocessing;
using Maldact.Core.Streaming;
namespace Maldact.Backend.Preprocessing.Pipelines;

/// <summary>Runs several preprocessing steps in order.</summary>
public class LinearPipelineCompositePreprocessor : IDataPreprocessor 
{
    private readonly IDataPreprocessor[] _steps;
    
    /// <inheritdoc />
    public int InputDimension { get; }
    
    /// <inheritdoc />
    public int OutputDimension { get; }

    /// <summary>Creates a pipeline.</summary>
    /// <param name="steps">The steps, in order.</param>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// The output dimension of a step differs from the input dimension of the next one.
    /// </exception>
    public LinearPipelineCompositePreprocessor(IList<IDataPreprocessor> steps) 
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0) throw new ArgumentException("Pipeline must contain at least one step.", nameof(steps));

        _steps = steps.ToArray();
        
        InputDimension = _steps[0].InputDimension;
        OutputDimension = _steps[^1].OutputDimension;

        for (int i = 0; i < _steps.Length - 1; i++)
        {
            if (_steps[i].OutputDimension != _steps[i + 1].InputDimension)
            {
                throw new InvalidOperationException(
                    $"Pipeline dimension mismatch at step {i} to {i + 1}. " +
                    $"Output dimension {_steps[i].OutputDimension} does not match input dimension {_steps[i + 1].InputDimension}.");
            }
        }
    }
    
    /// <inheritdoc />
    public void Process(PipelineChunk chunk) 
    {
        if (chunk.CurrentData.Length == 0) return;

        foreach (var step in _steps) 
        {
            step.Process(chunk);
        }
    }
}
