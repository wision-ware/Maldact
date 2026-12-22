using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>
/// Base class for the <c>config set</c> commands: checks that a file is valid, then saves its full path in the
/// configuration index.
/// </summary>
/// <typeparam name="TSettings">The command's arguments.</typeparam>
/// <typeparam name="TConfig">The type of configuration the file must contain.</typeparam>
public abstract class BaseConfigSetCommand<TSettings, TConfig>(ITerminal terminal, IConfigurationIndexManager configurationIndexManager)
    : AsyncCommand<TSettings> 
    where TSettings : SetSettings 
    where TConfig : class, new()
{
    /// <summary>Name of the configuration, for messages.</summary>
    protected abstract string SubsystemLabel { get; }

    /// <summary>Returns a copy of the index with the new path.</summary>
    /// <param name="baseIndex">The current index.</param>
    /// <param name="verifiedPath">Full path of the checked file, or <see langword="null"/> to remove the entry.</param>
    protected abstract ConfigurationIndex ApplyMutation(ConfigurationIndex baseIndex, string? verifiedPath);

    /// <inheritdoc />
    protected sealed override Task<int> ExecuteAsync(CommandContext context, TSettings settings, CancellationToken ct)
    {
        bool isResetSequence = string.Equals(settings.ConfigFilePath, "null", StringComparison.OrdinalIgnoreCase);
        string? resolvedPath = isResetSequence ? null : Path.GetFullPath(settings.ConfigFilePath);

        if (resolvedPath != null && !configurationIndexManager.Verify<TConfig>(resolvedPath))
        {
            terminal.Error.MarkupLine($"[bold red]Error:[/] The provided path for [yellow]{SubsystemLabel}[/] does not contain a valid schema format.");
            return Task.FromResult(1);
        }

        var currentIndex = configurationIndexManager.GetCurrentState() 
                           ?? new ConfigurationIndex(null, null, null, null);

        var updatedIndex = ApplyMutation(currentIndex, resolvedPath);
        configurationIndexManager.SetNewState(updatedIndex);

        string actionMessage = resolvedPath == null ? "cleared from" : "assigned within";
        terminal.Out.MarkupLine($"[bold green]✔[/] [white]{SubsystemLabel}[/] destination route has been successfully {actionMessage} the configuration index.");
        
        return Task.FromResult(0);
    }
}