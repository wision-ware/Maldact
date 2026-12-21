using Maldact.Backend.Server.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation;

/// <summary>
/// Starts an event when a class probability reaches a threshold, and ends it after a number of consecutive frames
/// below the threshold.
/// </summary>
/// <remarks>
/// An event spans its first to its last frame at or above the threshold. Shorter dips in between count towards its
/// score and centroid. An event that is still open when the stream ends is never returned.
/// </remarks>
public class ThresholdAttentionResultConsolidator : ITunableResultConsolidator
{
    private readonly float _threshold;
    private readonly int _hangFrames;
    private readonly double _frameRateHz;
    private readonly ClassificationClass[] _classes;
    
    private long _totalFramesProcessed;
    
    // sums over the frames that belong to the event for certain
    private readonly double[] _centroidAccumulators;
    private readonly double[] _centroidWeightTotals;
    
    // sums over the current dip below the threshold:
    // added to the event if it recovers, dropped if it ends
    private readonly double[] _pendingCentroidAccumulators;
    private readonly double[] _pendingWeightTotals;
    
    private readonly long[] _beginIndices;
    private readonly long[] _lastHitIndices;
    private readonly bool[] _active;

    private readonly TimeStamper _stamper;
    
    private readonly List<ResultEntry> _yieldBuffer = new();

    /// <summary>Creates a consolidator for one stream.</summary>
    /// <param name="frameRateHz">Rate of the prediction frames, in Hz.</param>
    /// <param name="sessionStartTime">Time of the stream's first frame.</param>
    /// <param name="classes">The classes, in the order of the model's outputs.</param>
    /// <param name="threshold">Probability at or above which a frame belongs to an event.</param>
    /// <param name="hangFrames">Number of consecutive frames below the threshold after which the event ends.</param>
    public ThresholdAttentionResultConsolidator(
        double frameRateHz, 
        StreamTime sessionStartTime, 
        ClassificationClass[] classes, 
        float threshold,
        int hangFrames)
    {
        _frameRateHz = frameRateHz;
        _classes = classes;
        _threshold = threshold;
        _hangFrames = hangFrames;
        
        _centroidAccumulators = new double[classes.Length];
        _centroidWeightTotals = new double[classes.Length];
        _pendingCentroidAccumulators = new double[classes.Length];
        _pendingWeightTotals = new double[classes.Length];
        
        _beginIndices = new long[classes.Length];
        _lastHitIndices = new long[classes.Length];
        _active = new bool[classes.Length];
        
        _stamper = new TimeStamper(frameRateHz, sessionStartTime);
    }

    /// <inheritdoc />
    public void Consolidate(PipelineChunk chunk)
    {
        ReadOnlySpan<float> input = chunk.CurrentData;
        _yieldBuffer.Clear();

        if (input.Length > 0)
        {
            int numClasses = _classes.Length;
            int timeSteps = input.Length / numClasses;

            for (int t = 0; t < timeSteps; t++)
            {
                _totalFramesProcessed++;
                int offset = t * numClasses;

                for (var j = 0; j < numClasses; j++)
                {
                    float prob = input[offset + j];

                    if (prob >= _threshold)
                    {
                        if (!_active[j])
                        {
                            _active[j] = true;
                            _beginIndices[j] = _totalFramesProcessed;
                            
                            _centroidAccumulators[j] = 0;
                            _centroidWeightTotals[j] = 0;
                            _pendingCentroidAccumulators[j] = 0;
                            _pendingWeightTotals[j] = 0;
                        }
                        
                        _lastHitIndices[j] = _totalFramesProcessed; 
                        
                        // the event recovered, so the frames of the dip belong to it
                        _centroidAccumulators[j] += _pendingCentroidAccumulators[j] + (_totalFramesProcessed * prob);
                        _centroidWeightTotals[j] += _pendingWeightTotals[j] + prob;
                        
                        _pendingCentroidAccumulators[j] = 0;
                        _pendingWeightTotals[j] = 0;
                    }
                    else if (_active[j])
                    {
                        long framesSinceLastHit = _totalFramesProcessed - _lastHitIndices[j];
                        
                        if (framesSinceLastHit >= _hangFrames)
                        {
                            var eventDurationFrames = _lastHitIndices[j] - _beginIndices[j] + 1; 
                            var centroidIndex = _centroidAccumulators[j] / _centroidWeightTotals[j];
                            var meanScore = (float)(_centroidWeightTotals[j] / eventDurationFrames);

                            _yieldBuffer.Add(new ResultEntry(
                                _classes[j],
                                _stamper.GetTime(_beginIndices[j]),
                                _stamper.GetTime(_lastHitIndices[j]),
                                _stamper.GetTime((long)centroidIndex),
                                meanScore,
                                Guid.NewGuid().ToString("N")
                            ));

                            _active[j] = false;
                        }
                        else
                        {
                            _pendingCentroidAccumulators[j] += _totalFramesProcessed * prob;
                            _pendingWeightTotals[j] += prob;
                        }
                    }
                }
            }
        }

        chunk.TransitionToConsolidated(_yieldBuffer.Count > 0 ? _yieldBuffer.ToArray() : Array.Empty<ResultEntry>());
    }

    /// <inheritdoc />
    public ConsolidatorConfiguration GetConsolidatorConfiguration() => new BasicConfiguration
    {
        ClassNames = _classes.Select(c => c.ClassName).ToArray(),
        FrameRateHz = _frameRateHz,
        Threshold = _threshold,
        HangFrames = _hangFrames
    };
}