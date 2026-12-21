using Maldact.Backend.ML.Training.BatchFormatting;
using Maldact.Backend.ML.Training.Data;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Builders;

/// <summary>Connects raw data loaders to the batch layout of a model.</summary>
public static class DataLoaderBuilderExtensions
{
    /// <summary>Wraps a raw loader so that it yields batches for the given model.</summary>
    /// <param name="rawDatasetLoader">The loader to read windows from.</param>
    /// <param name="modelSpecification">Supplies the algorithm and the window size and stride.</param>
    /// <param name="trainingConfiguration">Supplies the batch size and the number of batches per epoch.</param>
    /// <param name="seed">If set, windows are sampled sequentially so that runs are reproducible.</param>
    /// <exception cref="InvalidOperationException">
    /// The sample rate is not positive, or the window size, stride, or batch size is missing.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The batch size or the number of batches per epoch is missing or not positive.
    /// </exception>
    /// <exception cref="NotSupportedException">The algorithm is unknown.</exception>
    public static IFormattedLabeledTrainingDataLoader AddFormatting(
        this IRawLabeledTrainingDataLoader rawDatasetLoader,
        ModelSpecification modelSpecification, 
        TrainingConfiguration trainingConfiguration, 
        int? seed = null)
    {
        if (rawDatasetLoader == null) throw new ArgumentNullException(nameof(rawDatasetLoader));
        if (modelSpecification == null) throw new ArgumentNullException(nameof(modelSpecification));
        if (trainingConfiguration == null) throw new ArgumentNullException(nameof(trainingConfiguration));

        if (rawDatasetLoader.SampleRateHz <= 0) 
            throw new InvalidOperationException("Raw dataset loader must provide a strictly positive sample rate.");

        var windowSize = modelSpecification.WindowSize 
            ?? throw new InvalidOperationException("Model specification must define a positive WindowSize.");
            
        var windowStride = modelSpecification.WindowStride 
            ?? throw new InvalidOperationException("Model specification must define a positive WindowStride.");
            
        var batchSize = trainingConfiguration.BatchSize 
            ?? throw new InvalidOperationException("Training configuration must define a strictly positive BatchSize.");

        TimeSpan windowLength = TimeSpan.FromSeconds(windowSize / rawDatasetLoader.SampleRateHz);
        TimeSpan strideLength = TimeSpan.FromSeconds(windowStride / rawDatasetLoader.SampleRateHz);
        
        string[] classNames = rawDatasetLoader.Classes.Select(c => c.ClassName).ToArray();

        ILabeledBatchFormatter formatter = modelSpecification.Algorithm switch
        {
            ModelSpecification.AlgorithmType.Cnn => new CnnLabeledBatchFormatter(classNames, windowLength),
            ModelSpecification.AlgorithmType.Gru => new GruLabeledBatchFormatter(classNames, windowLength),
            ModelSpecification.AlgorithmType.TreeEnsemble => new TreeLabeledBatchFormatter(classNames, windowLength),
            _ => throw new NotSupportedException($"Algorithm {modelSpecification.Algorithm} does not have a supported batch formatter.")
        };

        return new StreamingDataLoader(
            rawDatasetLoader,
            formatter,
            batchSize,
            trainingConfiguration.BatchesPerEpoch ?? 0, 
            strideLength,
            windowLength,
            seed: seed
        );
    }
}