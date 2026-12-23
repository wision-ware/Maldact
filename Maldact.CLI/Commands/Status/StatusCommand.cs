using System.Net.Sockets;
using System.Security.Authentication;
using Maldact.Backend.Diagnostics;
using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Spectre.Console.Cli;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Status;

/// <summary>Arguments of <c>status</c>.</summary>
public sealed class StatusSettings : ConnectionSettings
{
}

/// <summary>
/// The <c>status</c> command: shows the registered configuration files, the connection, and the server's
/// metrics if it can be reached.
/// </summary>
public sealed class StatusCommand(
    StatusView view,
    IConfigurationInspector configurationInspector,
    IConnectionResolver connectionResolver) : AsyncCommand<StatusSettings>
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(4);

    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, StatusSettings settings, CancellationToken ct)
    {
        var connection = connectionResolver.GetConnection(settings);
        var files = configurationInspector.Inspect();
        var probe = connection is null ? null : await ProbeAsync(connection);

        view.Show(files, connection, probe);
        return 0;
    }

    /// <summary>Contacts the server. A failure is part of the status, not an error of the command.</summary>
    private static async Task<ServerProbe> ProbeAsync(ConnectionStateIndex connection)
    {
        using var timeoutCts = new CancellationTokenSource(ProbeTimeout);
        bool authenticated = false;

        try
        {
            await using var client = await MaldactClient.ConnectAsync(connection, timeoutCts.Token);
            authenticated = true;

            var response = await client.SendControlCommandAsync(new StatusServerCommand(), timeoutCts.Token);
            return new ServerProbe(authenticated, DiagnosticMetricsSerializer.DeserializeFromString(response.Payload ?? "{}"));
        }
        catch (AuthenticationException)
        {
            return new ServerProbe(authenticated, Failure: ProbeFailure.Unauthorized);
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException)
        {
            return new ServerProbe(authenticated, Failure: ProbeFailure.Unreachable);
        }
        catch (Exception ex)
        {
            return new ServerProbe(authenticated, Failure: ProbeFailure.Other, ErrorMessage: ex.Message);
        }
    }
}
