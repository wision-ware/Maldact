using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get server-configuration</c>.</summary>
public sealed class ConfigGetServerConfigurationSettings : GetSettings;

/// <summary>
/// The <c>config get server-configuration</c> command: prints the path of the registered server configuration.
/// </summary>
public sealed class ConfigGetServerConfigurationCommand(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ConfigGetServerConfigurationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetServerConfigurationSettings settings, CancellationToken ct)
    {
        var path = configurationIndexManager.GetCurrentState()?.ServerConfigurationPath;
        ConfigGetModelSpecificationCommand.RenderSingleComponentPath(terminal, "Backend Host Infrastructure Profile", path);
        return Task.FromResult(0);
    }
}