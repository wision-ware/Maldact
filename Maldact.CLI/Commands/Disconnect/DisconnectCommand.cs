using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Disconnect;

/// <summary>The <c>disconnect</c> command: deletes the saved connection. The server is not contacted.</summary>
public sealed class DisconnectCommand(ITerminal terminal, IConnectionStateIndexManager connectionStateIndexManager)
    : Command
{
    /// <inheritdoc />
    protected override int Execute(CommandContext context, CancellationToken ct)
    {
        connectionStateIndexManager.SetNewState(null);
        terminal.Out.MarkupLine("[bold green]✔ Successfully disconnected from the active server gateway profile.[/]");
        return 0;
    }
}