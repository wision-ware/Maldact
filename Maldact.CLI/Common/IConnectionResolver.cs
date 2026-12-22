using Maldact.Client.Indexing;

namespace Maldact.CLI.Common;

/// <summary>Finds the server connection that a command should use.</summary>
public interface IConnectionResolver
{
    /// <summary>
    /// Gets the connection given by the options, or the saved one if there are none. Prints an error if the options
    /// are incomplete.
    /// </summary>
    /// <param name="settings">The command's options.</param>
    /// <param name="connection">The connection, or <see langword="null"/> if none is given or saved.</param>
    /// <returns><see langword="false"/> if the options are incomplete.</returns>
    bool TryGetConnection(ConnectionSettings settings, out ConnectionStateIndex? connection);

    /// <summary>Like <see cref="TryGetConnection"/>, but also prints an error if there is no connection.</summary>
    /// <param name="settings">The command's options.</param>
    /// <returns>The connection, or <see langword="null"/> if an error was printed.</returns>
    ConnectionStateIndex? GetRequiredConnection(ConnectionSettings settings);
}
