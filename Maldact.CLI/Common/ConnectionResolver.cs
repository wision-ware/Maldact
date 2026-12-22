using Maldact.Client.Indexing;
using Maldact.Core.Server.Authentication;
using Spectre.Console;

namespace Maldact.CLI.Common;

/// <summary>Uses the connection options if there are any, otherwise the saved connection.</summary>
public sealed class ConnectionResolver(ITerminal terminal, IConnectionStateIndexManager connectionStateIndexManager)
    : IConnectionResolver
{
    private const int DefaultPort = 5000;

    /// <inheritdoc />
    public bool TryGetConnection(ConnectionSettings settings, out ConnectionStateIndex? connection)
    {
        if (settings.Host is null && settings.Port is null && settings.AccessKey is null)
        {
            connection = connectionStateIndexManager.GetCurrentState();
            return true;
        }

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.AccessKey))
        {
            terminal.Error.MarkupLine("[bold red]Error:[/] A direct connection needs both [grey]--host[/] and [grey]--key[/].");
            connection = null;
            return false;
        }

        connection = new ConnectionStateIndex
        {
            Host = settings.Host,
            Port = settings.Port ?? DefaultPort,
            AuthToken = new AuthToken(settings.AccessKey)
        };
        return true;
    }

    /// <inheritdoc />
    public ConnectionStateIndex? GetRequiredConnection(ConnectionSettings settings)
    {
        if (TryGetConnection(settings, out var connection) && connection is null)
        {
            terminal.Error.MarkupLine("[bold red]Connection Error:[/] No active connection found. Run the [grey]connect[/] " +
                                      "command first, or pass [grey]--host[/] and [grey]--key[/].");
        }

        return connection;
    }
}
