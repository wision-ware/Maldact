using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.BatchFormatting;

/// <summary>Formats training windows into batches for the CNN, with one target per timestep and class.</summary>
public class CnnLabeledBatchFormatter : ILabeledBatchFormatter
{
    private readonly string[] _classes;
    private readonly double _windowDurationMs;

    /// <summary>Creates a formatter.</summary>
    /// <param name="classes">Class names, in the order of the model's outputs.</param>
    /// <param name="windowDuration">Duration of every window.</param>
    /// <exception cref="ArgumentException"><paramref name="classes"/> is empty.</exception>
    public CnnLabeledBatchFormatter(string[] classes, TimeSpan windowDuration)
    {
        ArgumentNullException.ThrowIfNull(classes);
        if (classes.Length == 0) throw new ArgumentException("At least one class must be defined.", nameof(classes));
        
        _classes = classes;
        _windowDurationMs = windowDuration.TotalMilliseconds;
    }

    /// <inheritdoc />
    /// <returns>
    /// Features of shape [batch, timesteps, features] and targets of shape [batch, timesteps, classes].
    /// </returns>
    /// <exception cref="InvalidOperationException">The windows differ in size.</exception>
    public FormattedLabeledBatch Format(IReadOnlyList<RawTrainingWindow> rawBatch)
    {
        ArgumentNullException.ThrowIfNull(rawBatch);
        if (rawBatch.Count == 0) return FormattedLabeledBatch.Empty;
        
        int batchSize = rawBatch.Count;
        int seqLen = rawBatch[0].Features.Length;
        int featureDim = rawBatch[0].Features[0].Length; 

        float[] flatFeatures = new float[batchSize * seqLen * featureDim];
        
        for (int b = 0; b < batchSize; b++)
        {
            var window = rawBatch[b];
            if (window.Features.Length != seqLen)
                throw new InvalidOperationException($"Jagged batch: Window {b} has {window.Features.Length} timesteps, expected {seqLen}.");
            
            for (int s = 0; s < seqLen; s++)
            {
                var stepFeatures = window.Features[s];
                if (stepFeatures.Length != featureDim)
                    throw new InvalidOperationException($"Jagged batch: Window {b}, step {s} has {stepFeatures.Length} features, expected {featureDim}.");
                
                for (int f = 0; f < featureDim; f++)
                {
                    flatFeatures[(b * seqLen * featureDim) + (s * featureDim) + f] = stepFeatures[f];
                }
            }
        }

        return new FormattedLabeledBatch
        {
            FlattenedFeatures = flatFeatures,
            FeatureShape = [batchSize, seqLen, featureDim],
            FlattenedTargets = TargetLabelingMath.CalculateSequenceTargets(
                rawBatch, _classes, _windowDurationMs, seqLen),
            TargetShape = [batchSize, seqLen, _classes.Length]
        };
    }
}