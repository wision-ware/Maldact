using System.ComponentModel;
using Maldact.Backend.Server.ControlProtocol.Responses;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Results;

/// <summary>
/// Base class for the <c>results</c> commands: connects to the server, sends one request, and prints the response.
/// </summary>
/// <typeparam name="TSettings">The command's arguments.</typeparam>
public abstract class BaseResultsCommand<TSettings>(ITerminal terminal, IConnectionResolver connectionResolver)
    : AsyncCommand<TSettings> where TSettings : ConnectionSettings
{
    /// <inheritdoc />
    protected sealed override async Task<int> ExecuteAsync(CommandContext context, TSettings settings, CancellationToken ct)
    {
        terminal.Error.MarkupLine("[grey]Connecting to active server control channel...[/]");
        
        var connection = connectionResolver.GetRequiredConnection(settings);
        if (connection == null) return -1;

        try
        { 
            await using var client = await MaldactClient.ConnectAsync(connection);
            
            terminal.Error.MarkupLine("[grey]Sending request...[/]");
            var response = await SendServerRequestAsync(client, settings);

            switch (response.Type)
            {
                case ResponseType.Ok:
                    if (response?.Payload == null || string.IsNullOrWhiteSpace(response.Payload))
                    {
                        terminal.Error.MarkupLine("[yellow]Empty response: No inference logs found matching your request.[/]");
                        return 0;
                    }
                    
                    terminal.WriteRaw(response.Payload);
                    return 0;
                
                case ResponseType.Error:
                    terminal.Error.MarkupLine($"[red]Server Error: {response.Message}[/]");
                    return 1;
                
                default:
                    terminal.Error.MarkupLine("[red]Communication Error: Unknown response type[/]");
                    return -1;
            }
            
        }
        catch (Exception ex)
        {
            terminal.Error.MarkupLine("[bold red]Connection Error:[/] Communication with the remote server was lost.");
            terminal.Error.MarkupLine($"[red]Error details:[/] {ex.Message}");
            return -1;
        }
    }

    /// <summary>Sends the command's request.</summary>
    /// <param name="client">An authenticated client.</param>
    /// <param name="settings">The command's arguments.</param>
    /// <returns>The server's response.</returns>
    protected abstract Task<ServerResponse> SendServerRequestAsync(MaldactClient client, TSettings settings);
}