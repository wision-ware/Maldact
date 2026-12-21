using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;

namespace Maldact.Backend.ML.Consolidation.Tuning.Optimizers.BruteForce;

/// <summary>Base class for optimizers that try every combination on a fixed grid. Scores are ignored.</summary>
public abstract class BruteForceGridOptimizer : IConsolidatorOptimizer, IDisposable
{
    /// <summary>The window lengths to try, in frames.</summary>
    protected static readonly int[] FrameWindows = [2, 4, 8, 16, 32];
    
    /// <summary>Rate of the prediction frames, in Hz.</summary>
    protected readonly double FrameRateHz;
    
    /// <summary>The classes, in the order of the model's outputs.</summary>
    protected readonly ClassificationClass[] Classes;
    
    private readonly IEnumerator<ITunableResultConsolidator> _gridSearch;
    
    /// <summary>Initializes the search.</summary>
    /// <param name="frameRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    protected BruteForceGridOptimizer(double frameRateHz, ClassificationClass[] classes)
    {
        FrameRateHz = frameRateHz;
        Classes = classes;
        _gridSearch = GenerateGrid().GetEnumerator();
    }
    
    /// <inheritdoc />
    public ITunableResultConsolidator? SuggestNext(float? score) => _gridSearch.MoveNext() ? _gridSearch.Current : null;
    
    /// <summary>Yields a consolidator for each grid point.</summary>
    protected abstract IEnumerable<ITunableResultConsolidator> GenerateGrid();

    /// <inheritdoc />
    public void Dispose()
    {
        _gridSearch.Dispose();
        GC.SuppressFinalize(this);
    }
}