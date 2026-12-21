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
public sealed class ConfigGetModelSpecificationCommand : AsyncCommand<ConfigGetModelSpecificationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetModelSpecificationSettings settings, CancellationToken ct)
    {
        var path = GlobalConfigurationIndexManager.GetCurrentState()?.ModelSpecificationPath;
        RenderSingleComponentPath("Neural Network Topology Specification", path);
        return Task.FromResult(0);
    }

    /// <summary>Prints a registered path, or an error if there is none.</summary>
    internal static void RenderSingleComponentPath(string label, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            Terminal.Error.MarkupLine($"[grey]{label}:[/] [bold red]No configuration target file indexed.[/]");
            return;
        }
        Terminal.Out.MarkupLine($"[grey]{label} target path:[/] [bold white]{path}[/]");
    }
}