namespace Maldact.Core.ML;

/// <summary>A class that the model can detect.</summary>
/// <param name="ClassName">The class label, as written in the dataset manifest.</param>
public record ClassificationClass(string ClassName)
{
    public override string ToString() => ClassName;
}