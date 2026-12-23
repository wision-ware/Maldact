using Maldact.CLI.Errors;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Common;

/// <summary>Finds the server connection that a command should use.</summary>
public interface IConnectionResolver
{
    /// <summary>Gets the connection given by the options, or the saved one if there are none.</summary>
    /// <param name="settings">The command's options.</param>
    /// <returns>The connection, or <see langword="null"/> if none is given or saved.</returns>
    /// <exception cref="CliException">The options are incomplete.</exception>
    ConnectionStateIndex? GetConnection(ConnectionSettings settings);

    /// <summary>Like <see cref="GetConnection"/>, but fails if there is no connection.</summary>
    /// <param name="settings">The command's options.</param>
    /// <exception cref="CliException">The options are incomplete, or no connection is given or saved.</exception>
    ConnectionStateIndex GetRequiredConnection(ConnectionSettings settings);
}
