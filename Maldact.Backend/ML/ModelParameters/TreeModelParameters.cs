using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.ModelParameters;

/// <summary>A trained tree ensemble, in ML.NET's model format.</summary>
/// <param name="Payload">The serialized model, including its input schema.</param>
public sealed record TreeModelParameters(ReadOnlyMemory<byte> Payload) : IModelParameters
{
    /// <inheritdoc />
    public ReadOnlyMemory<byte> ToBytes() => Payload;
}