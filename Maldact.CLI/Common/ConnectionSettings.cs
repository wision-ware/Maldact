using System.ComponentModel;
using Maldact.Client.Indexing;
using Maldact.Core.Server.Authentication;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Common;

/// <summary>Shared options of the commands that connect to a server.</summary>
/// <remarks>The options replace the saved connection as a whole. The two are never combined.</remarks>
public abstract class ConnectionSettings : GlobalCommandSettings
{
    private const int DefaultPort = 5000;

    /// <summary>Host name or IP address of the server to use instead of the saved connection.</summary>
    [CommandOption("--host <host>")]
    [Description("Server to use instead of the saved connection. Requires --key.")]
    public string? Host { get; init; }

    /// <summary>The server's control port. Defaults to 5000.</summary>
    [CommandOption("--port <port>")]
    [Description("Control port of the server given by --host. Defaults to 5000.")]
    public int? Port { get; init; }

    /// <summary>The access key for <see cref="Host"/>.</summary>
    [CommandOption("--key <accessKey>")]
    [Description("Access key for the server given by --host.")]
    public string? AccessKey { get; init; }

    /// <summary>
    /// Gets the connection given by the options, or the saved one if there are none. Prints an error if the options
    /// are incomplete.
    /// </summary>
    /// <param name="connection">The connection, or <see langword="null"/> if none is given or saved.</param>
    /// <returns><see langword="false"/> if the options are incomplete.</returns>
    public bool TryGetConnection(out ConnectionStateIndex? connection)
    {
        if (Host is null && Port is null && AccessKey is null)
        {
            connection = GlobalConnectionStateIndexManager.GetCurrentState();
            return true;
        }

        if (string.IsNullOrWhiteSpace(Host) || string.IsNullOrWhiteSpace(AccessKey))
        {
            Terminal.Error.MarkupLine("[bold red]Error:[/] A direct connection needs both [grey]--host[/] and [grey]--key[/].");
            connection = null;
            return false;
        }

        connection = new ConnectionStateIndex
        {
            Host = Host,
            Port = Port ?? DefaultPort,
            AuthToken = new AuthToken(AccessKey)
        };
        return true;
    }

    /// <summary>Like <see cref="TryGetConnection"/>, but also prints an error if there is no connection.</summary>
    /// <returns>The connection, or <see langword="null"/> if an error was printed.</returns>
    public ConnectionStateIndex? GetRequiredConnection()
    {
        if (TryGetConnection(out var connection) && connection is null)
        {
            Terminal.Error.MarkupLine("[bold red]Connection Error:[/] No active connection found. Run the [grey]connect[/] " +
                                      "command first, or pass [grey]--host[/] and [grey]--key[/].");
        }

        return connection;
    }
}
