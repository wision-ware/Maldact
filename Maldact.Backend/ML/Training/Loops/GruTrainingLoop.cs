using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Modules;
using Maldact.Core.Data;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Training.Loops;

using TorchSharp;
using static TorchSharp.torch;

/// <summary>
/// Trains a GRU network with the Adam optimizer and binary cross-entropy loss, and keeps the weights with the
/// lowest validation loss.
/// </summary>
public class GruTrainingLoop : ITrainingLoop
{
    private readonly TimeSeriesGru _model;
    
    /// <summary>Creates a training loop.</summary>
    /// <param name="model">The network to train. Not disposed by the loop.</param>
    public GruTrainingLoop(TimeSeriesGru model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
    }
    
    /// <summary>Maximum number of epochs.</summary>
    public required int MaxEpochs { get; init; }

    /// <summary>Learning rate of the Adam optimizer.</summary>
    public required double LearningRate { get; init; }

    /// <summary>Number of epochs without a lower validation loss after which training stops early.</summary>
    public required int Patience { get; init; }

    /// <summary>The device to train on.</summary>
    public required Device Device { get; init; }

    /// <summary>Seed for Torch's random generators, or <see langword="null"/> to leave them alone.</summary>
    public int? Seed { get; init; }

    /// <inheritdoc />
    public async Task<IModelParameters> RunAsync(
        IFormattedLabeledTrainingDataLoader dataLoader, 
        IProgress<EpochMetrics>? progress = null, 
        CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            _model.to(Device);
                        
            if (Seed.HasValue)
            {
                random.manual_seed(Seed.Value);
                if (Device.type == DeviceType.CUDA)
                {
                    cuda.manual_seed(Seed.Value);
                    cuda.manual_seed_all(Seed.Value);
                }
            }
                
            using var criterion = nn.BCEWithLogitsLoss(); 
            using var optimizer = optim.Adam(_model.parameters(), lr: LearningRate);

            double bestValLoss = double.MaxValue;
            int currentPatience = 0;
            
            // checkpoints go to a file because TorchSharp closes the stream it saves to
            string checkpointPath = Path.GetTempFileName();
            bool hasCheckpoint = false;

            try
            {
                for (int epoch = 0; epoch < MaxEpochs; epoch++)
                {
                    ct.ThrowIfCancellationRequested();

                    _model.train();
                    double trainLossSum = 0;
                    int trainBatches = 0;

                    foreach (var batch in dataLoader.GenerateBatches())
                    {
                        ct.ThrowIfCancellationRequested();

                        // frees the tensors of this batch
                        using var d = NewDisposeScope();

                        var x = tensor(batch.FlattenedFeatures, batch.FeatureShape).to(Device);
                        var y = tensor(batch.FlattenedTargets, batch.TargetShape).to(Device);

                        optimizer.zero_grad();
                        
                        var predictions = _model.forward(x);
                        var loss = criterion.forward(predictions, y);
                            
                        loss.backward();
                        optimizer.step();

                        trainLossSum += loss.ToSingle();
                        trainBatches++;
                    }

                    _model.eval();
                    double valLossSum = 0;
                    int valBatches = 0;

                    using (no_grad())
                    {
                        foreach (var batch in dataLoader.GetValidationBatches())
                        {
                            ct.ThrowIfCancellationRequested();
                            using var d = NewDisposeScope();

                            var x = tensor(batch.FlattenedFeatures, batch.FeatureShape).to(Device);
                            var y = tensor(batch.FlattenedTargets, batch.TargetShape).to(Device);

                            var predictions = _model.forward(x);
                            var loss = criterion.forward(predictions, y);

                            valLossSum += loss.ToSingle();
                            valBatches++;
                        }
                    }

                    double avgTrainLoss = trainBatches > 0 ? trainLossSum / trainBatches : 0;
                    double avgValLoss = valBatches > 0 ? valLossSum / valBatches : 0;

                    if (avgValLoss < bestValLoss)
                    {
                        bestValLoss = avgValLoss;
                        currentPatience = 0;

                        _model.save(checkpointPath);
                        hasCheckpoint = true;
                    }
                    else 
                    {
                        currentPatience++;
                    }
                    
                    progress?.Report(new EpochMetrics(
                        epoch + 1, 
                        MaxEpochs, 
                        avgTrainLoss, 
                        avgValLoss, 
                        currentPatience, 
                        Patience));
                    
                    if (currentPatience >= Patience) break;
                }

                if (!hasCheckpoint)
                {
                    _model.save(checkpointPath);
                }

                byte[] finalWeights = File.ReadAllBytes(checkpointPath);
                return (IModelParameters)new TorchModelParameters(finalWeights);
            }
            finally
            {
                if (File.Exists(checkpointPath))
                {
                    File.Delete(checkpointPath);
                }
            }
        }, ct);
    }
}