using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Server;

/// <summary>Arguments of <c>server stop</c>.</summary>
public sealed class ServerStopSettings : ConnectionSettings
{
}

/// <summary>The <c>server stop</c> command: stops the connected server. Requires an admin key.</summary>
public sealed class ServerStopCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : AsyncCommand<ServerStopSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ServerStopSettings settings, CancellationToken ct)
    {
        var connection = connectionResolver.GetRequiredConnection(settings);
        if (connection == null) return -1;

        terminal.Error.MarkupLine("[grey]Connecting to server control channel...[/]");

        try
        {
            await using var client = await MaldactClient.ConnectAsync(connection);
            
            terminal.Error.MarkupLine("[grey]Sending stop command to the server...[/]");
            var response = await client.SendControlCommandAsync(new StopServerCommand());
            switch (response.Type)
            {
                case ResponseType.Ok:
                    terminal.Out.MarkupLine("[bold green]✔ Server stop command completed successfully.[/]");
                    break;
                case ResponseType.Error:
                    terminal.Error.MarkupLine($"[bold red]Error: {response.Message}[/]");
                    break;
                default:
                    throw new ArgumentOutOfRangeException("Unexpected response type: " + response.Type);
            }
            return 0;
        }
        catch (Exception ex)
        {
            terminal.Error.MarkupLine("[bold red]Connection Error:[/] Communication with the remote server was lost.");
            terminal.Error.MarkupLine($"[red]Error details:[/] {ex.Message}");
            return -1;
        }
    }
}