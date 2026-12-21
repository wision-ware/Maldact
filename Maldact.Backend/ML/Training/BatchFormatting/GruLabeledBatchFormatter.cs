using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.BatchFormatting;

/// <summary>Formats training windows into batches for the GRU, with one target per timestep and class.</summary>
public class GruLabeledBatchFormatter : ILabeledBatchFormatter
{
    private readonly string[] _classes;
    private readonly double _windowDurationMs;

    /// <summary>Creates a formatter.</summary>
    /// <param name="classes">Class names, in the order of the model's outputs.</param>
    /// <param name="windowDuration">Duration of every window.</param>
    /// <exception cref="ArgumentException"><paramref name="classes"/> is empty.</exception>
    public GruLabeledBatchFormatter(string[] classes, TimeSpan windowDuration)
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

        var batchSize = rawBatch.Count;
        var seqLen = rawBatch[0].Features.Length;
        var featureDim = seqLen > 0 ? rawBatch[0].Features[0].Length : 0;
        var numClasses = _classes.Length;
        
        var flatFeatures = new float[batchSize * seqLen * featureDim];

        for (var b = 0; b < batchSize; b++)
        {
            var window = rawBatch[b];

            if (window.Features.Length != seqLen)
                throw new InvalidOperationException($"Jagged batch detected: Window {b} has {window.Features.Length} timesteps, expected {seqLen}.");

            for (var s = 0; s < seqLen; s++)
            {
                if (window.Features[s].Length != featureDim)
                    throw new InvalidOperationException($"Jagged batch detected: Window {b}, step {s} has {window.Features[s].Length} features, expected {featureDim}.");

                window.Features[s].AsSpan().CopyTo(
                    flatFeatures.AsSpan((b * seqLen * featureDim) + (s * featureDim), featureDim)
                );
            }
        }

        return new FormattedLabeledBatch
        {
            FlattenedFeatures = flatFeatures,
            FeatureShape = [batchSize, seqLen, featureDim],
            FlattenedTargets = TargetLabelingMath.CalculateSequenceTargets(rawBatch, _classes, _windowDurationMs, seqLen),
            TargetShape = [batchSize, seqLen, numClasses]
        };
    }
}