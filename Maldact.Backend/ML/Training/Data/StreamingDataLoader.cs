using Maldact.Core.Data;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.Data;

/// <summary>Loads windows from a dataset and formats them into batches.</summary>
public class StreamingDataLoader : IFormattedLabeledTrainingDataLoader
{
    private readonly IRawLabeledTrainingDataLoader _dataLoader;
    private readonly ILabeledBatchFormatter _formatter;
    private readonly int _batchSize;
    private readonly int _batchesPerEpoch;
    private readonly TimeSpan _windowDuration;
    private readonly TimeSpan _stride;
    private readonly int? _seed;

    /// <summary>Creates a loader.</summary>
    /// <param name="dataLoader">The dataset to read from.</param>
    /// <param name="formatter">Formats the windows for the model.</param>
    /// <param name="batchSize">Number of windows per batch.</param>
    /// <param name="batchesPerEpoch">Number of training batches per epoch.</param>
    /// <param name="stride">Time between the starts of consecutive validation windows.</param>
    /// <param name="windowDuration">Duration of every window.</param>
    /// <param name="seed">
    /// If set, training windows are read one by one instead of in parallel, so that a seeded dataset yields the
    /// same batches on every run. The value itself is not used.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The batch size, number of batches, or window duration is not positive.
    /// </exception>
    public StreamingDataLoader(
        IRawLabeledTrainingDataLoader dataLoader, 
        ILabeledBatchFormatter formatter, 
        int batchSize,
        int batchesPerEpoch,
        TimeSpan stride,
        TimeSpan windowDuration,
        int? seed = null)
    {
        ArgumentNullException.ThrowIfNull(dataLoader);
        ArgumentNullException.ThrowIfNull(formatter);
        if (batchSize <= 0) throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be greater than zero.");
        if (batchesPerEpoch <= 0) throw new ArgumentOutOfRangeException(nameof(batchesPerEpoch), "Batches per epoch must be greater than zero.");
        if (windowDuration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(windowDuration), "Window duration must be greater than zero.");

        _dataLoader = dataLoader;
        _formatter = formatter;
        _batchSize = batchSize;
        _batchesPerEpoch = batchesPerEpoch;
        _stride = stride;
        _windowDuration = windowDuration;
        _seed = seed;
    }

    /// <inheritdoc />
    public IEnumerable<FormattedLabeledBatch> GenerateBatches()
    {
        var batchWindows = new RawTrainingWindow[_batchSize];

        for (int i = 0; i < _batchesPerEpoch; i++)
        {
            
            if (_seed is null)
                Parallel.For(0, _batchSize, b =>
                {
                    batchWindows[b] = _dataLoader.GetRandomTrainingWindow(_windowDuration);
                });
            else  // the order in which threads draw random windows is not reproducible
                for (var b = 0; b < _batchSize; b++)
                {
                    batchWindows[b] = _dataLoader.GetRandomTrainingWindow(_windowDuration);
                }

            yield return _formatter.Format(batchWindows);
        }
    }

    /// <inheritdoc />
    public IEnumerable<FormattedLabeledBatch> GetValidationBatches()
    {
        var currentBatch = new List<RawTrainingWindow>(_batchSize);

        foreach (var window in _dataLoader.GetSequentialWindows(_windowDuration, _stride))
        {
            currentBatch.Add(window);

            if (currentBatch.Count < _batchSize) continue;
            
            yield return _formatter.Format(currentBatch);
            currentBatch.Clear();
        }
        
        if (currentBatch.Count > 0)
        {
            yield return _formatter.Format(currentBatch);
        }
    }
}