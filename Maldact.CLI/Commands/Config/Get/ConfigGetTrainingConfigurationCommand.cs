using Maldact.Client.Indexing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get training-configuration</c>.</summary>
public sealed class ConfigGetTrainingConfigurationSettings : GetSettings;

/// <summary>
/// The <c>config get training-configuration</c> command: prints the path of the registered training configuration.
/// </summary>
public sealed class ConfigGetTrainingConfigurationCommand : AsyncCommand<ConfigGetTrainingConfigurationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetTrainingConfigurationSettings settings, CancellationToken ct)
    {
        var path = GlobalConfigurationIndexManager.GetCurrentState()?.TrainingConfigurationPath;
        ConfigGetModelSpecificationCommand.RenderSingleComponentPath("Model Pipeline Training Criteria", path);
        return Task.FromResult(0);
    }
}