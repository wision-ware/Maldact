using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;

namespace Maldact.Core.ML.Training;

/// <summary>Trains a model.</summary>
public interface ITrainingLoop
{
    /// <summary>Trains the model and returns its parameters.</summary>
    /// <param name="dataLoader">Supplies the training and validation batches.</param>
    /// <param name="progress">Receives a report after each epoch.</param>
    /// <param name="cancellationToken">Cancels training.</param>
    Task<IModelParameters> RunAsync(
        IFormattedLabeledTrainingDataLoader dataLoader, 
        IProgress<EpochMetrics>? progress = null,
        CancellationToken cancellationToken = default);
}