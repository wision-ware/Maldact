using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Spectre.Console.Cli;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results latest</c>.</summary>
public class ResultsLatestSettings : ConnectionSettings
{
    
}

/// <summary>The <c>results latest</c> command: prints the result with the latest start time.</summary>
public sealed class ResultsLatestCommand(ResultsView view, IConnectionResolver connectionResolver, IServerConnector connector)
    : BaseResultsCommand<ResultsLatestSettings>(view, connectionResolver, connector)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsLatestSettings settings) =>
        client.SendControlCommandAsync(new ResultsLatestServerCommand());
}