using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Results;

/// <summary>Arguments of <c>results latest</c>.</summary>
public class ResultsLatestSettings : ConnectionSettings
{
    
}

/// <summary>The <c>results latest</c> command: prints the result with the latest start time.</summary>
public sealed class ResultsLatestCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : BaseResultsCommand<ResultsLatestSettings>(terminal, connectionResolver)
{
    /// <inheritdoc />
    protected override Task<ServerResponse> SendServerRequestAsync(MaldactClient client, ResultsLatestSettings settings) =>
        client.SendControlCommandAsync(new ResultsLatestServerCommand());
}