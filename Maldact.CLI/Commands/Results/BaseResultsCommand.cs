using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Spectre.Console.Cli;
using Maldact.CLI.Rendering;
using Maldact.Client.Networking;

namespace Maldact.CLI.Commands.Results;

/// <summary>
/// Base class for the <c>results</c> commands: connects to the server, sends one request, and prints the response.
/// </summary>
/// <typeparam name="TSettings">The command's arguments.</typeparam>
public abstract class BaseResultsCommand<TSettings>(
    ResultsView view,
    IConnectionResolver connectionResolver,
    IServerConnector connector) : AsyncCommand<TSettings> where TSettings : ConnectionSettings
{
    /// <inheritdoc />
    protected sealed override async Task<int> ExecuteAsync(CommandContext context, TSettings settings, CancellationToken ct)
    {
        view.ShowConnecting();
        
        var connection = connectionResolver.GetRequiredConnection(settings);
        await using var client = await connector.ConnectAsync(connection);
        ServerResponse response;

        try
        { 
            view.ShowSending();
            response = await SendServerRequestAsync(client, settings);
        }
        catch (Exception ex) when (ex is not FormatException) // the query contains an invalid time
        {
            throw CliException.ConnectionLost(ex);
        }

        switch (response.Type)
        {
            case ResponseType.Ok:
                view.ShowResults(response.Payload);
                return 0;
            
            case ResponseType.Error:
                throw new CliException("Server Error", response.Message);
            
            default:
                throw new CliException("Communication Error", "Unknown response type");
        }
    }

    /// <summary>Sends the command's request.</summary>
    /// <param name="client">An authenticated client.</param>
    /// <param name="settings">The command's arguments.</param>
    /// <returns>The server's response.</returns>
    protected abstract Task<ServerResponse> SendServerRequestAsync(MaldactClient client, TSettings settings);
}
