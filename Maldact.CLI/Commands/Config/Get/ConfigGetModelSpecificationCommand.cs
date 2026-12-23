using Maldact.CLI.Rendering;
using Spectre.Console.Cli;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get model-specification</c>.</summary>
public sealed class ConfigGetModelSpecificationSettings : GetSettings;

/// <summary>
/// The <c>config get model-specification</c> command: prints the path of the registered model specification.
/// </summary>
public sealed class ConfigGetModelSpecificationCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ConfigGetModelSpecificationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetModelSpecificationSettings settings, CancellationToken ct)
    {
        var path = configurationIndexManager.GetCurrentState()?.ModelSpecificationPath;
        view.ShowPath("Neural Network Topology Specification", path);
        return Task.FromResult(0);
    }
}
