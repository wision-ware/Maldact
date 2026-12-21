using Maldact.Core.ML.Consolidation.Tuning;

namespace Maldact.Backend.ML.Consolidation.Tuning.Optimizers;

/// <summary>
/// Alternates between several optimizers, taking one candidate from each in turn. Each optimizer sees only the
/// scores of its own candidates.
/// </summary>
public class SequentialCompositeOptimizer : IConsolidatorOptimizer
{
    private readonly IConsolidatorOptimizer[] _optimizers;
    private readonly float?[] _scoreTracker;
    
    private int _currentIndex;
    private int _previousIndex;
    private bool _isExhausted;

    /// <summary>Creates a composite optimizer.</summary>
    /// <param name="optimizers">The optimizers to alternate between.</param>
    /// <exception cref="ArgumentException">The list is empty.</exception>
    public SequentialCompositeOptimizer(IList<IConsolidatorOptimizer> optimizers)
    {
        ArgumentNullException.ThrowIfNull(optimizers);
        
        _optimizers = optimizers.ToArray();
        
        if (_optimizers.Length == 0)
            throw new ArgumentException("Composite optimizer requires at least one underlying optimizer.", nameof(optimizers));

        _scoreTracker = new float?[_optimizers.Length];
        
        // start at the end, so that the first candidate comes from index 0
        _previousIndex = _optimizers.Length - 1;
    }

    /// <inheritdoc />
    public ITunableResultConsolidator? SuggestNext(float? previousScore)
    {
        if (_isExhausted) return null;
        
        // the score belongs to the optimizer that proposed the previous candidate
        _scoreTracker[_previousIndex] = previousScore;
        
        ITunableResultConsolidator? candidate = null;
        int exhaustCounter = 0;
        
        while (candidate == null)
        {
            if (exhaustCounter >= _optimizers.Length)
            {
                _isExhausted = true;
                return null;
            }
            
            candidate = _optimizers[_currentIndex].SuggestNext(_scoreTracker[_currentIndex]);

            _previousIndex = _currentIndex;
            
            _currentIndex = (_currentIndex + 1) % _optimizers.Length;
            
            exhaustCounter++;
        }
        
        return candidate; 
    }
}