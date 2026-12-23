using System.Net.Sockets;
using System.Security.Authentication;
using Maldact.CLI.Errors;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;

namespace Maldact.CLI.Common;

/// <summary>Connects with <see cref="MaldactClient"/>.</summary>
public sealed class ServerConnector : IServerConnector
{
    /// <inheritdoc />
    public async Task<MaldactClient> ConnectAsync(ConnectionStateIndex connection, CancellationToken ct = default)
    {
        try
        {
            return await MaldactClient.ConnectAsync(connection, ct);
        }
        catch (AuthenticationException)
        {
            throw new CliException("Authentication Failed", "The server rejected the provided token.");
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException)
        {
            throw new CliException("Network Error", $"Could not reach the server at {connection.Host}:{connection.Port}.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw CliException.ConnectionLost(ex);
        }
    }
}
