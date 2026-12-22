using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Core.Config.ConfigDefinitions;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set server-configuration</c>.</summary>
public sealed class ConfigSetServerConfigurationSettings : SetSettings;

/// <summary>
/// The <c>config set server-configuration</c> command: registers a server configuration for later commands.
/// </summary>
public sealed class ConfigSetServerConfigurationCommand(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetServerConfigurationSettings, ServerConfiguration>(terminal, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Server Configuration";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { ServerConfigurationPath = verifiedPath };
}