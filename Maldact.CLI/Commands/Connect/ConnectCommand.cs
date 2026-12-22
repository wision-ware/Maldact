using Spectre.Console.Cli;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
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
public sealed class ConnectCommand(
    ConnectionView view,
    IServerConnector connector,
    IConnectionStateIndexManager connectionStateIndexManager) : AsyncCommand<ConnectSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ConnectSettings settings, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(settings.Host))
        {
            throw new CliException("Error", "Server host address cannot be empty.");
        }

        view.ShowConnecting(settings.Host, settings.Port);

        var connection = new ConnectionStateIndex
        {
            Host = settings.Host,
            Port = settings.Port,
            AuthToken = new AuthToken(settings.AuthToken)
        };

        // only checks the connection, later commands open their own
        await using var client = await connector.ConnectAsync(connection);
        
        connectionStateIndexManager.SetNewState(connection);
        
        view.ShowConnected();
        return 0;
    }
}
