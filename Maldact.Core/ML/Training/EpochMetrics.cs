namespace Maldact.Core.ML.Training;

/// <summary>Progress of training after one epoch.</summary>
/// <param name="Epoch">Number of the epoch, starting from 1.</param>
/// <param name="MaxEpochs">Maximum number of epochs.</param>
/// <param name="TrainLoss">Mean loss over the training batches.</param>
/// <param name="ValLoss">Mean loss over the validation batches.</param>
/// <param name="PatienceElapsed">Epochs since the validation loss last improved.</param>
/// <param name="MaxPatience">Number of such epochs after which training stops.</param>
public sealed record EpochMetrics(
    int Epoch, 
    int MaxEpochs, 
    double TrainLoss, 
    double ValLoss, 
    int PatienceElapsed, 
    int MaxPatience
);