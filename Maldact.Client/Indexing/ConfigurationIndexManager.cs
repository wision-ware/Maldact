using Maldact.Core.Config;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Client.Indexing;

/// <summary>Makes <see cref="GlobalConfigurationIndexManager"/> available as a service.</summary>
public sealed class ConfigurationIndexManager : IConfigurationIndexManager
{
    /// <inheritdoc />
    public void SetNewState(ConfigurationIndex? newState) => GlobalConfigurationIndexManager.SetNewState(newState);

    /// <inheritdoc />
    public ConfigurationIndex? GetCurrentState() => GlobalConfigurationIndexManager.GetCurrentState();

    /// <inheritdoc />
    public IConfigurationProvider<ServerConfiguration>? GetServerConfigurationProvider() =>
        GlobalConfigurationIndexManager.GetServerConfigurationProvider();

    /// <inheritdoc />
    public IConfigurationProvider<ModelSpecification>? GetModelSpecificationProvider() =>
        GlobalConfigurationIndexManager.GetModelSpecificationProvider();

    /// <inheritdoc />
    public IConfigurationProvider<PreprocessingContract>? GetPreprocessingContractProvider() =>
        GlobalConfigurationIndexManager.GetPreprocessingContractProvider();

    /// <inheritdoc />
    public IConfigurationProvider<TrainingConfiguration>? GetTrainingConfigurationProvider() =>
        GlobalConfigurationIndexManager.GetTrainingConfigurationProvider();

    /// <inheritdoc />
    public bool Verify<TConfig>(string filePath) where TConfig : class, new() =>
        GlobalConfigurationIndexManager.Verify<TConfig>(filePath);
}
