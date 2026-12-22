using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Core.Config.ConfigDefinitions;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set preprocessing-contract</c>.</summary>
public sealed class ConfigSetPreprocessingContractSettings : SetSettings;

/// <summary>
/// The <c>config set preprocessing-contract</c> command: registers a preprocessing contract for later commands.
/// </summary>
public sealed class ConfigSetPreprocessingContractCommand(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetPreprocessingContractSettings, PreprocessingContract>(terminal, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Preprocessing Contract";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { PreprocessingContractPath = verifiedPath };
}