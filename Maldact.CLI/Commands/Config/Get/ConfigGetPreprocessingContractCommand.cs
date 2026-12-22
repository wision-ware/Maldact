using Maldact.CLI.Rendering;
using Spectre.Console.Cli;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Config.Get;

/// <summary>Arguments of <c>config get preprocessing-contract</c>.</summary>
public sealed class ConfigGetPreprocessingContractSettings : GetSettings;

/// <summary>
/// The <c>config get preprocessing-contract</c> command: prints the path of the registered preprocessing contract.
/// </summary>
public sealed class ConfigGetPreprocessingContractCommand(ConfigView view, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<ConfigGetPreprocessingContractSettings>
{
    /// <inheritdoc />
    protected override Task<int> ExecuteAsync(CommandContext context, ConfigGetPreprocessingContractSettings settings, CancellationToken ct)
    {
        var path = configurationIndexManager.GetCurrentState()?.PreprocessingContractPath;
        view.ShowPath("Signal Preprocessing Data Contract", path);
        return Task.FromResult(0);
    }
}