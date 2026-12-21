using Maldact.CLI.Common;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>Shared arguments of the <c>config set</c> commands.</summary>
public class SetSettings : GlobalCommandSettings
{
    /// <summary>Path of the configuration file, or the word <see langword="null"/> to remove the entry.</summary>
    [CommandArgument(0, "[configFilePath]")]
    public string ConfigFilePath { get; init; } = string.Empty;
}