namespace Maldact.Backend.ML.Inference.OverlapMerging;

/// <summary>Keeps the higher of the earlier and the newer prediction.</summary>
public readonly struct MaxMerger : IOverlapMerger
{
    /// <inheritdoc />
    /// <exception cref="ArgumentException">The spans differ in length.</exception>
    public void Merge(Span<float> head, ReadOnlySpan<float> tail)
    {
        if (head.Length != tail.Length)
            throw new ArgumentException("Span lengths must match to perform an overlap merge.");

        for (int c = 0; c < head.Length; c++)
        {
            head[c] = MathF.Max(head[c], tail[c]);
        }
    }
}