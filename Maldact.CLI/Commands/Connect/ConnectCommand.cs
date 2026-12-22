using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Net.Sockets;
using System.Security.Authentication;
using Maldact.CLI.Common;
using Maldact.Client;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Core.Server.Authentication;

namespace Maldact.CLI.Commands.Connect;

/// <summary>Arguments of <c>connect</c>.</summary>
public sealed class ConnectSettings : GlobalCommandSettings
{
    /// <summary>Host name or IP address of the server.</summary>
    [CommandArgument(0, "[host]")]
    public string Host { get; init; } = string.Empty;

    /// <summary>The server's control port.</summary>
    [CommandArgument(1, "[port]")]
    public int Port { get; init; } = 5000;

    /// <summary>The access key.</summary>
    [CommandArgument(2, "[authToken]")] 
    public string AuthToken { get; init; } = string.Empty;
}

/// <summary>
/// The <c>connect</c> command: logs in to a server and, if that works, saves the connection for later commands.
/// </summary>
public sealed class ConnectCommand(ITerminal terminal, IConnectionStateIndexManager connectionStateIndexManager)
    : AsyncCommand<ConnectSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ConnectSettings settings, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            terminal.Error.MarkupLine("[bold red]Error:[/] Server host address cannot be empty.");
            return -1;
        }

        terminal.Error.MarkupLine($"[grey]Attempting to connect to {settings.Host}:{settings.Port}...[/]");

        var connection = new ConnectionStateIndex
        {
            Host = settings.Host,
            Port = settings.Port,
            AuthToken = new AuthToken(settings.AuthToken)
        };

        try
        {
            // only checks the connection, later commands open their own
            await using var client = await MaldactClient.ConnectAsync(connection);
            
            connectionStateIndexManager.SetNewState(connection);
            
            terminal.Out.MarkupLine("[bold green]✔ Connection verified and saved successfully.[/]");
            return 0;
        }
        catch (AuthenticationException)
        {
            terminal.Error.MarkupLine("[bold red]Authentication Failed:[/] The server rejected the provided token.");
            return 1;
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException)
        {
            terminal.Error.MarkupLine($"[bold red]Network Error:[/] Could not reach the server at {settings.Host}:{settings.Port}.");
            return 1;
        }
        catch (Exception ex)
        {
            terminal.Error.MarkupLine("[bold red]Connection Error:[/] Communication with the remote server was lost.");
            terminal.Error.MarkupLine($"[red]Error details:[/] {ex.Message}");
            return 1;
        }
    }
}