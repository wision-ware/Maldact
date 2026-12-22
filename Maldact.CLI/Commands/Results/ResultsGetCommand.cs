using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results get</c>.</summary>
public sealed class ResultsGetSettings : ConnectionSettings
{
    /// <summary>IDs of the results to print.</summary>
    [CommandArgument(0, "[result-ids]")]
    public string[] ResultIds { get; init; } = [];
}

/// <summary>The <c>results get</c> command: prints results by ID.</summary>
public sealed class ResultsGetCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : BaseResultsCommand<ResultsGetSettings>(terminal, connectionResolver)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsGetSettings settings) =>
        client.SendControlCommandAsync(new ResultsGetServerCommand(settings.ResultIds));
}