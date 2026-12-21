namespace Maldact.Core.ML.Training;

/// <summary>The learned parameters of a trained model.</summary>
public interface IModelParameters
{
    /// <summary>Gets the parameters in the serialized form stored in the deployment artifact.</summary>
    public ReadOnlyMemory<byte> ToBytes();
}