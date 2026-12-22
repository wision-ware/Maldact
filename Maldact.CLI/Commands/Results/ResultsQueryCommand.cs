using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Core.ML;
using Maldact.Core.Results;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results query</c>.</summary>
public sealed class ResultsQuerySettings : QuerySettings;

/// <summary>The <c>results query</c> command: prints results selected by time and class.</summary>
public sealed class ResultsQueryCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : BaseResultsCommand<ResultsQuerySettings>(terminal, connectionResolver)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsQuerySettings settings) =>
        client.SendControlCommandAsync(new ResultsQueryServerCommand(settings.Query));
}