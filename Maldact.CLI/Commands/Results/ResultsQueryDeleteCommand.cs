using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Help;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results query delete</c>.</summary>
public sealed class ResultsQueryDeleteSettings : QuerySettings;

/// <summary>The <c>results query delete</c> command: deletes results selected by time and class.</summary>
public sealed class ResultsQueryDeleteCommand(ResultsView view, IConnectionResolver connectionResolver, IServerConnector connector)
    : BaseResultsCommand<ResultsQueryDeleteSettings>(view, connectionResolver, connector)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsQueryDeleteSettings settings) =>
        client.SendControlCommandAsync(new ResultsQueryDeleteServerCommand(settings.Query));
}