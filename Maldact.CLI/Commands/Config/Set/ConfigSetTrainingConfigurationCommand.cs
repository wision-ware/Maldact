using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Spectre.Console.Cli;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set training-configuration</c>.</summary>
public sealed class ConfigSetTrainingConfigurationSettings : SetSettings;

/// <summary>
/// The <c>config set training-configuration</c> command: registers a training configuration for later commands.
/// </summary>
public sealed class ConfigSetTrainingConfigurationCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetTrainingConfigurationSettings, TrainingConfiguration>(view, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Training Configuration";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { TrainingConfigurationPath = verifiedPath };
}