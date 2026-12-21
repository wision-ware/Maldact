using Maldact.Core.ML.Training;


namespace Maldact.Backend.ML.Training.BatchFormatting;

/// <summary>Converts labeled events to training targets. Several classes can be active at once.</summary>
public static class TargetLabelingMath
{
    /// <summary>
    /// Computes one target per window and class: 1 if an event of the class overlaps the window, otherwise 0.
    /// </summary>
    /// <param name="rawBatch">The windows to label.</param>
    /// <param name="classes">
    /// Class names, in the order of the model's outputs. Events of other classes are ignored.
    /// </param>
    /// <param name="windowDurationMs">Duration of each window, in milliseconds.</param>
    /// <returns>The targets, stored as [window * classes + class].</returns>
    /// <exception cref="ArgumentOutOfRangeException">The window duration is not positive.</exception>
    public static float[] CalculateWindowTargets(
        IReadOnlyList<RawTrainingWindow> rawBatch, 
        string[] classes, 
        double windowDurationMs)
    {
        ArgumentNullException.ThrowIfNull(rawBatch);
        ArgumentNullException.ThrowIfNull(classes);
        if (windowDurationMs <= 0) throw new ArgumentOutOfRangeException(nameof(windowDurationMs), "Window duration must be greater than zero.");

        int numClasses = classes.Length;
        float[] flatTargets = new float[rawBatch.Count * numClasses];

        var classLookup = BuildClassLookup(classes);

        for (int b = 0; b < rawBatch.Count; b++)
        {
            var window = rawBatch[b];
            double windowStart = window.StartOffset.TotalMilliseconds;
            double windowEnd = windowStart + windowDurationMs;

            foreach (var ev in window.GroundTruthEvents)
            {
                if (windowEnd > ev.StartOffset.TotalMilliseconds && windowStart < ev.EndOffset.TotalMilliseconds)
                {
                    if (classLookup.TryGetValue(ev.Class.ClassName, out int classIdx))
                    {
                        flatTargets[(b * numClasses) + classIdx] = 1.0f;
                    }
                }
            }
        }
        return flatTargets;
    }

    /// <summary>
    /// Computes one target per timestep and class: 1 if an event of the class covers the timestep, otherwise 0.
    /// </summary>
    /// <param name="rawBatch">The windows to label.</param>
    /// <param name="classes">
    /// Class names, in the order of the model's outputs. Events of other classes are ignored.
    /// </param>
    /// <param name="windowDurationMs">Duration of each window, in milliseconds.</param>
    /// <param name="seqLen">Number of timesteps per window.</param>
    /// <returns>The targets, stored as [(window * timesteps + timestep) * classes + class].</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The window duration or <paramref name="seqLen"/> is not positive.
    /// </exception>
    public static float[] CalculateSequenceTargets(
        IReadOnlyList<RawTrainingWindow> rawBatch, 
        string[] classes, 
        double windowDurationMs, 
        int seqLen)
    {
        ArgumentNullException.ThrowIfNull(rawBatch);
        ArgumentNullException.ThrowIfNull(classes);
        if (windowDurationMs <= 0) throw new ArgumentOutOfRangeException(nameof(windowDurationMs), "Window duration must be greater than zero.");
        if (seqLen <= 0) throw new ArgumentOutOfRangeException(nameof(seqLen), "Sequence length must be greater than zero.");

        int batchSize = rawBatch.Count;
        int numClasses = classes.Length;
        float[] flatTargets = new float[batchSize * seqLen * numClasses];

        var classLookup = BuildClassLookup(classes);
        double msPerTimestep = windowDurationMs / seqLen;
        
        for (int b = 0; b < batchSize; b++)
        {
            var window = rawBatch[b];
            double windowStartMs = window.StartOffset.TotalMilliseconds;
            double windowEndMs = windowStartMs + windowDurationMs;

            foreach (var ev in window.GroundTruthEvents)
            {
                double evStart = ev.StartOffset.TotalMilliseconds;
                double evEnd = ev.EndOffset.TotalMilliseconds;

                if (evEnd <= windowStartMs || evStart >= windowEndMs) continue;

                if (!classLookup.TryGetValue(ev.Class.ClassName, out int classIdx)) continue;
                
                int startStep = Math.Max(0, (int)((evStart - windowStartMs) / msPerTimestep));
                int endStep = Math.Min(seqLen - 1, (int)((evEnd - windowStartMs) / msPerTimestep));
                
                for (int step = startStep; step <= endStep; step++)
                {
                    flatTargets[(b * seqLen * numClasses) + (step * numClasses) + classIdx] = 1.0f;
                }
            }
        }
        return flatTargets;
    }

    private static Dictionary<string, int> BuildClassLookup(string[] classes)
    {
        var lookup = new Dictionary<string, int>(classes.Length, StringComparer.Ordinal);
        for (int i = 0; i < classes.Length; i++)
        {
            lookup[classes[i]] = i;
        }
        return lookup;
    }
}