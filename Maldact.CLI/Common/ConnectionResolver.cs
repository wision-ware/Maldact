using Maldact.CLI.Errors;
using Maldact.Client.Indexing;
using Maldact.Core.Server.Authentication;

namespace Maldact.CLI.Common;

/// <summary>Uses the connection options if there are any, otherwise the saved connection.</summary>
public sealed class ConnectionResolver(IConnectionStateIndexManager connectionStateIndexManager) : IConnectionResolver
{
    private const int DefaultPort = 5000;

    /// <inheritdoc />
    public ConnectionStateIndex? GetConnection(ConnectionSettings settings)
    {
        if (settings.Host is null && settings.Port is null && settings.AccessKey is null)
        {
            return connectionStateIndexManager.GetCurrentState();
        }

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.AccessKey))
        {
            throw new CliException("Error", "A direct connection needs both --host and --key.");
        }

        return new ConnectionStateIndex
        {
            Host = settings.Host,
            Port = settings.Port ?? DefaultPort,
            AuthToken = new AuthToken(settings.AccessKey)
        };
    }

    /// <inheritdoc />
    public ConnectionStateIndex GetRequiredConnection(ConnectionSettings settings) =>
        GetConnection(settings) ?? throw new CliException(
            "Connection Error", "No active connection found. Run the connect command first, or pass --host and --key.");
}
