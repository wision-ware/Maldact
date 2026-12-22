using Maldact.Core.Config;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Client.Indexing;

/// <summary>Stores the paths of the registered configuration files.</summary>
public interface IConfigurationIndexManager
{
    /// <inheritdoc cref="GlobalConfigurationIndexManager.SetNewState"/>
    void SetNewState(ConfigurationIndex? newState);

    /// <inheritdoc cref="GlobalConfigurationIndexManager.GetCurrentState"/>
    ConfigurationIndex? GetCurrentState();

    /// <inheritdoc cref="GlobalConfigurationIndexManager.GetServerConfigurationProvider"/>
    IConfigurationProvider<ServerConfiguration>? GetServerConfigurationProvider();

    /// <inheritdoc cref="GlobalConfigurationIndexManager.GetModelSpecificationProvider"/>
    IConfigurationProvider<ModelSpecification>? GetModelSpecificationProvider();

    /// <inheritdoc cref="GlobalConfigurationIndexManager.GetPreprocessingContractProvider"/>
    IConfigurationProvider<PreprocessingContract>? GetPreprocessingContractProvider();

    /// <inheritdoc cref="GlobalConfigurationIndexManager.GetTrainingConfigurationProvider"/>
    IConfigurationProvider<TrainingConfiguration>? GetTrainingConfigurationProvider();

    /// <inheritdoc cref="GlobalConfigurationIndexManager.Verify{TConfig}"/>
    bool Verify<TConfig>(string filePath) where TConfig : class, new();
}
