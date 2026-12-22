using System.Buffers;
using Maldact.Backend.ML.Inference.OverlapMerging;
using Maldact.Backend.ML.Modules;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Microsoft.ML;

namespace Maldact.Backend.ML.Inference;

/// <summary>Runs a tree ensemble over a stream with a sliding window. Each window yields one output frame.</summary>
public class TreeInferenceEngine : IRawInferenceEngine
{
    private readonly PredictionEngine<TreeDataRow, TreePrediction> _model;
    private readonly int _featureDim;
    private readonly int _seqLength;
    private readonly int _stride;
    private readonly int _numClasses;
    
    private float[] _rollingBuffer;
    private int _bufferedFrames;
    
    // reused for every prediction
    private readonly float[] _flatWindowBuffer;
    private readonly TreeDataRow _reusableDataRow;
    private TreePrediction _reusablePrediction;
    
    /// <summary>Creates an engine for one stream.</summary>
    /// <param name="model">The trained model. Not disposed by this engine.</param>
    /// <param name="seqLength">Window size, in timesteps.</param>
    /// <param name="featureDim">Number of features per timestep.</param>
    /// <param name="stride">Window stride, in timesteps.</param>
    /// <param name="numClasses">Number of classes.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is not positive.</exception>
    public TreeInferenceEngine(
        PredictionEngine<TreeDataRow, TreePrediction> model,
        int seqLength, 
        int featureDim,
        int stride,
        int numClasses)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _seqLength = seqLength > 0 ? seqLength : throw new ArgumentOutOfRangeException(nameof(seqLength));
        _featureDim = featureDim > 0 ? featureDim : throw new ArgumentOutOfRangeException(nameof(featureDim));
        _stride = stride > 0 ? stride : throw new ArgumentOutOfRangeException(nameof(stride));
        _numClasses = numClasses > 0 ? numClasses : throw new ArgumentOutOfRangeException(nameof(numClasses));

        // leave some headroom so that the buffer rarely has to grow
        _rollingBuffer = new float[_seqLength * _featureDim * 4];
        _flatWindowBuffer = new float[_seqLength * _featureDim];
        
        // the row refers to the window buffer, so filling the buffer updates the row
        _reusableDataRow = new TreeDataRow 
        { 
            Features = _flatWindowBuffer, 
            Label = 0 
        };
        
        _reusablePrediction = new TreePrediction 
        {
            Probabilities = new float[numClasses] 
        };
    }

    /// <inheritdoc />
    public void Classify(PipelineChunk chunk)
    {
        if (chunk == null) throw new ArgumentNullException(nameof(chunk));
        ReadOnlySpan<float> inputData = chunk.CurrentData;
        if (inputData.Length == 0)
        {
            chunk.TransitionToInference(0);
            return;
        }

        int incomingFrames = inputData.Length / _featureDim;
        
        EnsureBufferCapacity(_bufferedFrames + incomingFrames);
        inputData.CopyTo(_rollingBuffer.AsSpan(_bufferedFrames * _featureDim));
        _bufferedFrames += incomingFrames;

        // count the windows first, to request a buffer of the right size
        int tempCount = _bufferedFrames;
        int windowCount = 0;
        while (tempCount >= _seqLength)
        {
            windowCount++;
            tempCount -= _stride;
        }

        Span<float> outputBuffer = chunk.TransitionToInference(windowCount * _numClasses);
        int currentOutOffset = 0;
        
        while (_bufferedFrames >= _seqLength)
        {
            Array.Copy(_rollingBuffer, 0, _flatWindowBuffer, 0, _seqLength * _featureDim);
            
            _model.Predict(_reusableDataRow, ref _reusablePrediction);
            
            Span<float> targetOutputFrame = outputBuffer.Slice(currentOutOffset * _numClasses, _numClasses);
            _reusablePrediction.Probabilities.AsSpan().CopyTo(targetOutputFrame);
            currentOutOffset++;
            
            // drop the frames that no later window needs
            int framesRemaining = _bufferedFrames - _stride;
            if (framesRemaining > 0)
            {
                Array.Copy(
                    sourceArray: _rollingBuffer, 
                    sourceIndex: _stride * _featureDim, 
                    destinationArray: _rollingBuffer, 
                    destinationIndex: 0, 
                    length: framesRemaining * _featureDim);
            }
            _bufferedFrames = framesRemaining;
        }
    }

    private void EnsureBufferCapacity(int requiredFrames)
    {
        int requiredFloats = requiredFrames * _featureDim;
        if (requiredFloats > _rollingBuffer.Length)
        {
            int newCapacity = Math.Max(_rollingBuffer.Length * 2, requiredFloats);
            var newBuffer = new float[newCapacity];
            Array.Copy(_rollingBuffer, 0, newBuffer, 0, _bufferedFrames * _featureDim);
            _rollingBuffer = newBuffer;
        }
    }

    /// <summary>Does nothing, because the model may be shared with other engines.</summary>
    public void Dispose()
    {
    }
}