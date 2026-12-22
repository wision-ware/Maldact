using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Help;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results query delete</c>.</summary>
public sealed class ResultsQueryDeleteSettings : QuerySettings;

/// <summary>The <c>results query delete</c> command: deletes results selected by time and class.</summary>
public sealed class ResultsQueryDeleteCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : BaseResultsCommand<ResultsQueryDeleteSettings>(terminal, connectionResolver)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsQueryDeleteSettings settings) =>
        client.SendControlCommandAsync(new ResultsQueryDeleteServerCommand(settings.Query));
}