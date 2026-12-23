using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Client.Indexing;

/// <summary>Checks the files in the configuration index.</summary>
/// <param name="indexManager">Provides the index.</param>
public sealed class ConfigurationInspector(IConfigurationIndexManager indexManager) : IConfigurationInspector
{
    /// <inheritdoc />
    public IReadOnlyList<ConfigurationFileReport>? Inspect()
    {
        var index = indexManager.GetCurrentState();
        if (index is null) return null;

        return
        [
            Check<ServerConfiguration>(ConfigurationKind.Server, index.ServerConfigurationPath),
            Check<PreprocessingContract>(ConfigurationKind.Preprocessing, index.PreprocessingContractPath),
            Check<TrainingConfiguration>(ConfigurationKind.Training, index.TrainingConfigurationPath),
            Check<ModelSpecification>(ConfigurationKind.Model, index.ModelSpecificationPath)
        ];
    }

    private ConfigurationFileReport Check<TConfig>(ConfigurationKind kind, string? path) where TConfig : class, new()
    {
        if (string.IsNullOrWhiteSpace(path)) return new(kind, null, ConfigurationFileState.Unset);
        if (!File.Exists(path)) return new(kind, path, ConfigurationFileState.NotFound);

        return new(kind, path, indexManager.Verify<TConfig>(path) ? ConfigurationFileState.Valid : ConfigurationFileState.Invalid);
    }
}
