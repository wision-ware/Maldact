namespace Maldact.Core.ML.Training;

/// <summary>Converts labeled windows into the layout a model expects.</summary>
public interface ILabeledBatchFormatter
{
    /// <summary>Combines windows into one batch.</summary>
    /// <param name="rawBatch">The windows. All must have the same number of timesteps and features.</param>
    FormattedLabeledBatch Format(IReadOnlyList<RawTrainingWindow> rawBatch);
}