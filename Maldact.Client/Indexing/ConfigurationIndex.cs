namespace Maldact.Client.Indexing;

/// <summary>
/// Paths of the registered configuration files. An entry is <see langword="null"/> if no file is registered.
/// </summary>
/// <param name="ServerConfigurationPath">Path of the server configuration.</param>
/// <param name="PreprocessingContractPath">Path of the preprocessing contract.</param>
/// <param name="TrainingConfigurationPath">Path of the training configuration.</param>
/// <param name="ModelSpecificationPath">Path of the model specification.</param>
public sealed record ConfigurationIndex(
    string? ServerConfigurationPath,
    string? PreprocessingContractPath,
    string? TrainingConfigurationPath,
    string? ModelSpecificationPath
);