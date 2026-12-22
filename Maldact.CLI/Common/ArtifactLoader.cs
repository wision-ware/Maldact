using Maldact.Backend.ML.Packaging;

namespace Maldact.CLI.Common;

/// <summary>Loads deployment artifacts from disk with <see cref="ArtifactManager"/>.</summary>
public sealed class ArtifactLoader : IArtifactLoader
{
    /// <inheritdoc />
    public Task<DeploymentArtifact> LoadAsync(string zipFilePath) => ArtifactManager.LoadDeploymentZipAsync(zipFilePath);
}
