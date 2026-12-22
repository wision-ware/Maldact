using Maldact.CLI.Errors;
using Spectre.Console.Cli;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Config.Set;

/// <summary>
/// Base class for the <c>config set</c> commands: checks that a file is valid, then saves its full path in the
/// configuration index.
/// </summary>
/// <typeparam name="TSettings">The command's arguments.</typeparam>
/// <typeparam name="TConfig">The type of configuration the file must contain.</typeparam>
public abstract class BaseConfigSetCommand<TSettings, TConfig>(ConfigView view, IConfigurationIndexManager configurationIndexManager)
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
            throw new CliException("Error", $"The provided path for {SubsystemLabel} does not contain a valid schema format.");
        }

        var currentIndex = configurationIndexManager.GetCurrentState() 
                           ?? new ConfigurationIndex(null, null, null, null);

        var updatedIndex = ApplyMutation(currentIndex, resolvedPath);
        configurationIndexManager.SetNewState(updatedIndex);

        view.ShowUpdated(SubsystemLabel, cleared: resolvedPath == null);
        
        return Task.FromResult(0);
    }
}
