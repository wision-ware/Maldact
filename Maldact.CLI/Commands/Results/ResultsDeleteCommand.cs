using Spectre.Console.Cli;
using System.ComponentModel;
using Maldact.Backend.Server.ControlProtocol.Responses;
using Maldact.CLI.Common;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results delete</c>.</summary>
public sealed class ResultsDeleteSettings : ConnectionSettings
{
    /// <summary>IDs of the results to delete.</summary>
    [CommandArgument(0, "[result-ids]")]
    public string[] ResultIds { get; init; } = [];
}

/// <summary>The <c>results delete</c> command: deletes results by ID.</summary>
public sealed class ResultsDeleteCommand(ResultsView view, IConnectionResolver connectionResolver, IServerConnector connector)
    : BaseResultsCommand<ResultsDeleteSettings>(view, connectionResolver, connector)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsDeleteSettings settings) =>
        client.SendControlCommandAsync(new ResultsDeleteServerCommand(settings.ResultIds));
}