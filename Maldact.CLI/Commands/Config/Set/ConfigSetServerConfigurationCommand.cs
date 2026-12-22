using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Spectre.Console.Cli;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set server-configuration</c>.</summary>
public sealed class ConfigSetServerConfigurationSettings : SetSettings;

/// <summary>
/// The <c>config set server-configuration</c> command: registers a server configuration for later commands.
/// </summary>
public sealed class ConfigSetServerConfigurationCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetServerConfigurationSettings, ServerConfiguration>(view, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Server Configuration";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { ServerConfigurationPath = verifiedPath };
}