using Maldact.CLI.Errors;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;

namespace Maldact.CLI.Common;

/// <summary>Connects to servers and explains why a connection failed.</summary>
public interface IServerConnector
{
    /// <summary>Connects to a server and logs in.</summary>
    /// <param name="connection">The server's address and the access key.</param>
    /// <param name="ct">Cancels connecting.</param>
    /// <exception cref="CliException">The server can't be reached or rejected the key.</exception>
    Task<MaldactClient> ConnectAsync(ConnectionStateIndex connection, CancellationToken ct = default);
}
