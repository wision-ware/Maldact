using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Spectre.Console.Cli;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Config;

/// <summary>Arguments of <c>config list</c>.</summary>
public sealed class ConfigListSettings : GlobalCommandSettings
{
}

/// <summary>
/// The <c>config list</c> command: shows the path of each registered configuration file and whether it is valid.
/// </summary>
public sealed class ConfigListCommand(ConfigView view, IConfigurationInspector configurationInspector)
    : AsyncCommand<ConfigListSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigListSettings settings, CancellationToken ct)
    {
        view.ShowFiles(configurationInspector.Inspect());
        return Task.FromResult(0);
    }
}
