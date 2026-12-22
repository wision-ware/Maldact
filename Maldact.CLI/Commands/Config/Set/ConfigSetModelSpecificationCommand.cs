using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Core.Config.ConfigDefinitions;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Arguments of <c>config set model-specification</c>.</summary>
public sealed class ConfigSetModelSpecificationSettings : SetSettings;

/// <summary>
/// The <c>config set model-specification</c> command: registers a model specification for later commands.
/// </summary>
public sealed class ConfigSetModelSpecificationCommand(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : BaseConfigSetCommand<ConfigSetModelSpecificationSettings, ModelSpecification>(terminal, configurationIndexManager)
{
    /// <inheritdoc />
    protected override string SubsystemLabel => "Model Specification";

    /// <inheritdoc />
    protected override ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath) =>
        baseIndex with { ModelSpecificationPath = verifiedPath };
}