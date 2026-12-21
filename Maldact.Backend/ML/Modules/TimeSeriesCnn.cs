namespace Maldact.Backend.ML.Modules;

using TorchSharp;
using TorchSharp.Modules;
using static TorchSharp.torch;
using static TorchSharp.torch.nn;

/// <summary>A 1D convolutional network that predicts classes for every timestep.</summary>
/// <remarks>
/// Each layer is a convolution followed by ReLU, padded to keep the sequence length. A final convolution with
/// kernel size 1 maps to the classes.
/// </remarks>
public class TimeSeriesCnn : Module<Tensor, Tensor>
{
    private readonly Module<Tensor, Tensor> _layers;

    /// <summary>Creates an untrained network.</summary>
    /// <param name="name">Name of the Torch module.</param>
    /// <param name="inputChannels">Number of features per timestep.</param>
    /// <param name="channelSizes">Output channels of each layer.</param>
    /// <param name="kernelSize">Kernel length, in timesteps.</param>
    /// <param name="numClasses">Number of classes.</param>
    /// <exception cref="ArgumentException"><paramref name="channelSizes"/> is empty.</exception>
    public TimeSeriesCnn(
        string name, 
        int inputChannels, 
        int[] channelSizes, 
        int kernelSize, 
        int numClasses) : base(name)
    {
        ArgumentNullException.ThrowIfNull(channelSizes);
        if (channelSizes.Length == 0) throw new ArgumentException("Network must contain at least one hidden layer.", nameof(channelSizes));

        var sequentialList = new List<Module<Tensor, Tensor>>();
        int currentInputChannels = inputChannels;

        foreach (int outChannels in channelSizes)
        {
            sequentialList.Add(Conv1d(currentInputChannels, outChannels, kernelSize, padding: Padding.Same));
            sequentialList.Add(ReLU());
            currentInputChannels = outChannels;
        }

        sequentialList.Add(Conv1d(currentInputChannels, numClasses, kernel_size: 1));

        _layers = Sequential(sequentialList.ToArray());

        RegisterComponents();
    }

    /// <summary>Runs the network.</summary>
    /// <param name="input">A tensor of shape [batch, timesteps, features].</param>
    /// <returns>Logits of shape [batch, timesteps, classes].</returns>
    public override Tensor forward(Tensor input)
    {
        using var permutedInput = input.permute(0, 2, 1).contiguous();
        
        using var convOutput = _layers.forward(permutedInput);
        
        return convOutput.permute(0, 2, 1).contiguous();
    }
}