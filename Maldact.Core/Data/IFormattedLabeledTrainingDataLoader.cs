using Maldact.Core.ML.Training;

namespace Maldact.Core.Data;

/// <summary>Supplies batches of labeled data in the layout a model expects.</summary>
public interface IFormattedLabeledTrainingDataLoader
{
    /// <summary>Samples one epoch of random training batches.</summary>
    IEnumerable<FormattedLabeledBatch> GenerateBatches();
    
    /// <summary>Iterates over the validation data in order. The last batch may be smaller than the others.</summary>
    IEnumerable<FormattedLabeledBatch> GetValidationBatches();
}