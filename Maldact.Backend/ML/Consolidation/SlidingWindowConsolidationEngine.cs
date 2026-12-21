using Maldact.Core.ML;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation;

/// <summary>Computes a running score over a sliding window. Implementations hold the state for one class.</summary>
public interface IWindowScorer
{
    /// <summary>Updates the score for the next frame.</summary>
    /// <param name="incomingValue">Probability of the frame entering the window.</param>
    /// <param name="exitingValue">
    /// Probability of the frame leaving the window, or 0 while the window is still filling.
    /// </param>
    /// <returns>The new score.</returns>
    float CalculateScore(float incomingValue, float exitingValue);
}

/// <summary>
/// Detects events per class by comparing a window's score with two thresholds. Shared by the sliding-window and
/// exponential consolidators.
/// </summary>
/// <typeparam name="TScorer">How to score a window. A struct, so that the JIT can inline it.</typeparam>
/// <remarks>
/// The score looks ahead: it covers the window's newest frames, while event boundaries and averages are taken at
/// the frame leaving the window. An event therefore starts up to one window before its high-probability frames. An
/// event that is still open when the stream ends is never returned.
/// </remarks>
public class SlidingWindowConsolidationEngine<TScorer> where TScorer : struct, IWindowScorer
{
    private readonly float _activationThreshold;
    private readonly float _deactivationThreshold;
    private readonly ClassificationClass[] _classes;
    private readonly int _windowSizeSamples;
    
    private long _totalSamplesProcessed;
    
    // the last windowSize frames, stored as [frame * classes + class]
    private readonly float[] _flatRingBuffer;
    private int _ringHead;

    private readonly TScorer[] _scorers;
    private readonly double[] _centroidAccumulators;
    private readonly double[] _centroidWeightTotals;
    private readonly long[] _beginIndices;
    private readonly bool[] _active;

    private readonly TimeStamper _stamper;
    private readonly List<ResultEntry> _yieldBuffer = [];

    /// <summary>Creates an engine for one stream.</summary>
    /// <param name="sampleRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="sessionStartTime">Time of the stream's first frame.</param>
    /// <param name="windowSizeSamples">Window length in frames, at least 1.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    /// <param name="activationThreshold">Score at or above which an event starts.</param>
    /// <param name="deactivationThreshold">Score at or below which an event ends.</param>
    /// <param name="scorerTemplate">The initial scorer, copied for each class.</param>
    public SlidingWindowConsolidationEngine(
        double sampleRateHz,
        StreamTime sessionStartTime,
        int windowSizeSamples,
        ClassificationClass[] classes,
        float activationThreshold,
        float deactivationThreshold,
        TScorer scorerTemplate)
    {
        _activationThreshold = activationThreshold;
        _deactivationThreshold = deactivationThreshold;
        _classes = classes;
        _windowSizeSamples = Math.Max(1, windowSizeSamples);
        
        _scorers = new TScorer[classes.Length];
        _beginIndices = new long[classes.Length];
        _active = new bool[classes.Length];
        _centroidAccumulators = new double[classes.Length];
        _centroidWeightTotals = new double[classes.Length];
        
        _flatRingBuffer = new float[_windowSizeSamples * classes.Length];

        for (int i = 0; i < classes.Length; i++)
        {
            // structs are copied, so every class gets its own state
            _scorers[i] = scorerTemplate;
        }
        
        _stamper = new TimeStamper(sampleRateHz, sessionStartTime);
    }

    /// <summary>Processes the next frames of the stream.</summary>
    /// <param name="input">Class probabilities, stored as [frame * classes + class].</param>
    /// <returns>The events that ended in these frames.</returns>
    /// <exception cref="ArgumentException">The input length is not a multiple of the number of classes.</exception>
    public ResultEntry[] Consolidate(ReadOnlySpan<float> input)
    {
        if (input.Length == 0) return [];
        
        int numClasses = _classes.Length;
        if (input.Length % numClasses != 0) 
            throw new ArgumentException("Dimension of the vectors doesnt match number of supplied classes!");
        
        _yieldBuffer.Clear();
        int timeSteps = input.Length / numClasses;

        for (int t = 0; t < timeSteps; t++)
        {
            _totalSamplesProcessed++;
            int inputOffset = t * numClasses;
            int ringOffset = _ringHead * numClasses;
            long trailingIndex = Math.Max(0L, _totalSamplesProcessed - _windowSizeSamples);
            
            for (var j = 0; j < numClasses; j++)
            {   
                float incomingValue = input[inputOffset + j];
                float exitingValue = _flatRingBuffer[ringOffset + j];
                
                _flatRingBuffer[ringOffset + j] = incomingValue;
                
                // by reference, otherwise the state change would be lost on a copy
                ref var scorer = ref _scorers[j];
                var currentScore = scorer.CalculateScore(incomingValue, exitingValue);

                if (_active[j])
                {
                    _centroidAccumulators[j] += trailingIndex * exitingValue;
                    _centroidWeightTotals[j] += exitingValue;

                    if (currentScore > _deactivationThreshold) continue;
                    
                    var durationSamples = Math.Max(1L, trailingIndex - _beginIndices[j]);
                    var weight = _centroidWeightTotals[j];
                    
                    var centroidIndex = weight > 0 ? (_centroidAccumulators[j] / weight) : trailingIndex;
                    var meanScore = (float)(weight / durationSamples);
                    
                    _yieldBuffer.Add(
                        new ResultEntry(
                            _classes[j],
                            _stamper.GetTime(_beginIndices[j]),
                            _stamper.GetTime(trailingIndex),
                            _stamper.GetTime(centroidIndex),
                            meanScore,
                            Guid.NewGuid().ToString("N")
                        )
                    );
                        
                    _active[j] = false;
                    _centroidAccumulators[j] = 0.0;
                    _centroidWeightTotals[j] = 0.0;
                }
                else
                {
                    if (currentScore < _activationThreshold) continue;
                    
                    _active[j] = true;
                    _beginIndices[j] = trailingIndex;
                    
                    _centroidAccumulators[j] += trailingIndex * exitingValue;
                    _centroidWeightTotals[j] += exitingValue;
                }
            }
            
            _ringHead = (_ringHead + 1) % _windowSizeSamples;
        }

        return _yieldBuffer.Count > 0 ? _yieldBuffer.ToArray() : [];
    }
}