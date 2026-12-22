using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Core.ML;
using Spectre.Console.Cli;
using Maldact.Core.Results;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results query</c>.</summary>
public sealed class ResultsQuerySettings : QuerySettings;

/// <summary>The <c>results query</c> command: prints results selected by time and class.</summary>
public sealed class ResultsQueryCommand(ResultsView view, IConnectionResolver connectionResolver, IServerConnector connector)
    : BaseResultsCommand<ResultsQuerySettings>(view, connectionResolver, connector)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsQuerySettings settings) =>
        client.SendControlCommandAsync(new ResultsQueryServerCommand(settings.Query));
}