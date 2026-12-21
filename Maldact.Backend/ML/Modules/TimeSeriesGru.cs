namespace Maldact.Backend.ML.Modules;

using TorchSharp;
using TorchSharp.Modules;
using static TorchSharp.torch;
using static TorchSharp.torch.nn;

/// <summary>A GRU network that predicts classes for every timestep, followed by a linear layer.</summary>
public class TimeSeriesGru : Module<Tensor, Tensor>
{
    private readonly GRU _gru;
    private readonly Module<Tensor, Tensor> _classifier;

    /// <summary>Creates an untrained network.</summary>
    /// <param name="name">Name of the Torch module.</param>
    /// <param name="inputDimension">Number of features per timestep.</param>
    /// <param name="hiddenSize">Size of the hidden state.</param>
    /// <param name="numLayers">Number of stacked GRU layers.</param>
    /// <param name="numClasses">Number of classes.</param>
    /// <param name="dropout">Dropout probability between stacked layers.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is not positive.</exception>
    public TimeSeriesGru(
        string name, 
        int inputDimension, 
        int hiddenSize, 
        int numLayers, 
        int numClasses, 
        double dropout) : base(name)
    {
        if (inputDimension <= 0) throw new ArgumentOutOfRangeException(nameof(inputDimension));
        if (hiddenSize <= 0) throw new ArgumentOutOfRangeException(nameof(hiddenSize));
        if (numClasses <= 0) throw new ArgumentOutOfRangeException(nameof(numClasses));

        _gru = GRU(
            inputSize: inputDimension, 
            hiddenSize: hiddenSize, 
            numLayers: numLayers, 
            batchFirst: true,
            dropout: dropout);
        
        _classifier = Linear(hiddenSize, numClasses);

        RegisterComponents();
    }

    /// <summary>Runs the network, starting from a zero hidden state.</summary>
    /// <param name="input">A tensor of shape [batch, timesteps, features].</param>
    /// <returns>Logits of shape [batch, timesteps, classes].</returns>
    public override Tensor forward(Tensor input)
    {
        var (gruOutput, hiddenState) = _gru.forward(input); 

        // both tensors hold native memory
        using var _ = hiddenState;
        using var __ = gruOutput;

        return _classifier.forward(gruOutput);
    }
}