using Maldact.CLI.Rendering;
using Spectre.Console.Cli;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get training-configuration</c>.</summary>
public sealed class ConfigGetTrainingConfigurationSettings : GetSettings;

/// <summary>
/// The <c>config get training-configuration</c> command: prints the path of the registered training configuration.
/// </summary>
public sealed class ConfigGetTrainingConfigurationCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ConfigGetTrainingConfigurationSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetTrainingConfigurationSettings settings, CancellationToken ct)
    {
        var path = configurationIndexManager.GetCurrentState()?.TrainingConfigurationPath;
        view.ShowPath("Model Pipeline Training Criteria", path);
        return Task.FromResult(0);
    }
}