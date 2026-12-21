using Maldact.Core.ML;
using Maldact.Core.ML.Training;

namespace Maldact.Core.Data;

/// <summary>Supplies labeled windows of a dataset, either sampled at random or in order.</summary>
public interface IRawLabeledTrainingDataLoader
{
    /// <summary>The classes in the dataset. Their order defines the model's output order.</summary>
    ClassificationClass[] Classes { get; }
    
    /// <summary>Sample rate of the data, in Hz.</summary>
    double SampleRateHz { get; }
    
    /// <summary>Samples a random window from the training streams. Must be safe to call from several threads.</summary>
    /// <param name="windowDuration">Length of the window.</param>
    /// <returns>The window's data and the events that overlap it.</returns>
    RawTrainingWindow GetRandomTrainingWindow(TimeSpan windowDuration);
    
    /// <summary>Slides a window over each validation stream.</summary>
    /// <param name="windowDuration">Length of each window.</param>
    /// <param name="stride">Time between the starts of consecutive windows.</param>
    /// <returns>
    /// The windows in order. A remainder shorter than <paramref name="windowDuration"/> at the end of a stream is
    /// skipped.
    /// </returns>
    IEnumerable<RawTrainingWindow> GetSequentialWindows(TimeSpan windowDuration, TimeSpan stride);
}