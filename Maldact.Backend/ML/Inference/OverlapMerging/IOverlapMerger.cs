namespace Maldact.Backend.ML.Inference.OverlapMerging;

/// <summary>Combines the predictions of overlapping windows for the same timestep.</summary>
public interface IOverlapMerger
{
    /// <summary>Merges earlier predictions into newer ones.</summary>
    /// <param name="newHeadFrame">Class probabilities from the newer window. Receives the result.</param>
    /// <param name="unresolvedTailFrame">Class probabilities for the same timestep from earlier windows.</param>
    void Merge(Span<float> newHeadFrame, ReadOnlySpan<float> unresolvedTailFrame);
}