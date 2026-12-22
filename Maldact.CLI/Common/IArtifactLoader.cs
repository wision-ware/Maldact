using Maldact.Backend.ML.Packaging;

namespace Maldact.CLI.Common;

/// <summary>Loads deployment artifacts.</summary>
public interface IArtifactLoader
{
    /// <summary>Loads an artifact from a zip file.</summary>
    /// <param name="zipFilePath">Path of the zip file.</param>
    Task<DeploymentArtifact> LoadAsync(string zipFilePath);
}
