using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Spectre.Console.Cli;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set preprocessing-contract</c>.</summary>
public sealed class ConfigSetPreprocessingContractSettings : SetSettings;

/// <summary>
/// The <c>config set preprocessing-contract</c> command: registers a preprocessing contract for later commands.
/// </summary>
public sealed class ConfigSetPreprocessingContractCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetPreprocessingContractSettings, PreprocessingContract>(view, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Preprocessing Contract";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { PreprocessingContractPath = verifiedPath };
}