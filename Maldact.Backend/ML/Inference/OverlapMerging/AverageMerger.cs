namespace Maldact.Backend.ML.Inference.OverlapMerging;

/// <summary>Averages the earlier and the newer prediction.</summary>
/// <remarks>
/// With more than two overlapping windows, the result is weighted towards the newest one, because each merge halves
/// the weight of the earlier ones.
/// </remarks>
public readonly struct AverageMerger : IOverlapMerger
{
    /// <inheritdoc />
    /// <exception cref="ArgumentException">The spans differ in length.</exception>
    public void Merge(Span<float> head, ReadOnlySpan<float> tail)
    {
        if (head.Length != tail.Length)
            throw new ArgumentException("Span lengths must match to perform an overlap merge.");

        for (int c = 0; c < head.Length; c++)
        {
            head[c] = (head[c] + tail[c]) / 2f;
        }
    }
}