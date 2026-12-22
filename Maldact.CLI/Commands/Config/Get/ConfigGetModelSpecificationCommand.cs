using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get model-specification</c>.</summary>
public sealed class ConfigGetModelSpecificationSettings : GetSettings;

/// <summary>
/// The <c>config get model-specification</c> command: prints the path of the registered model specification.
/// </summary>
public sealed class ConfigGetModelSpecificationCommand(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ConfigGetModelSpecificationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetModelSpecificationSettings settings, CancellationToken ct)
    {
        var path = configurationIndexManager.GetCurrentState()?.ModelSpecificationPath;
        RenderSingleComponentPath(terminal, "Neural Network Topology Specification", path);
        return Task.FromResult(0);
    }

    /// <summary>Prints a registered path, or an error if there is none.</summary>
    internal static void RenderSingleComponentPath(ITerminal terminal, string label, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            terminal.Error.MarkupLine($"[grey]{label}:[/] [bold red]No configuration target file indexed.[/]");
            return;
        }
        terminal.Out.MarkupLine($"[grey]{label} target path:[/] [bold white]{path}[/]");
    }
}