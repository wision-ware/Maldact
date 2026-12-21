using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.ModelParameters;

/// <summary>The weights of a GRU or CNN model, in TorchSharp's format.</summary>
/// <param name="Payload">The serialized weights.</param>
public sealed record TorchModelParameters(ReadOnlyMemory<byte> Payload) : IModelParameters
{
    /// <inheritdoc />
    public ReadOnlyMemory<byte> ToBytes() => Payload;
}