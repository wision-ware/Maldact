using Spectre.Console.Cli;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Server;

/// <summary>Arguments of <c>server stop</c>.</summary>
public sealed class ServerStopSettings : ConnectionSettings
{
}

/// <summary>The <c>server stop</c> command: stops the connected server. Requires an admin key.</summary>
public sealed class ServerStopCommand(
    ServerView view,
    IConnectionResolver connectionResolver,
    IServerConnector connector) : AsyncCommand<ServerStopSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ServerStopSettings settings, CancellationToken ct)
    {
        var connection = connectionResolver.GetRequiredConnection(settings);

        view.ShowConnecting();
        await using var client = await connector.ConnectAsync(connection);
        ServerResponse response;

        try
        {
            view.ShowSendingStop();
            response = await client.SendControlCommandAsync(new StopServerCommand());
        }
        catch (Exception ex)
        {
            throw CliException.ConnectionLost(ex);
        }

        switch (response.Type)
        {
            case ResponseType.Ok:
                view.ShowStopSent();
                return 0;
            
            case ResponseType.Error:
                throw new CliException("Error", response.Message);
            
            default:
                throw new CliException("Communication Error", "Unknown response type");
        }
    }
}
