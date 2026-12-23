using Maldact.CLI.Rendering;
using Spectre.Console.Cli;
using Maldact.Client.Indexing;

namespace Maldact.CLI.Commands.Disconnect;

/// <summary>The <c>disconnect</c> command: deletes the saved connection. The server is not contacted.</summary>
public sealed class DisconnectCommand(ConnectionView view, IConnectionStateIndexManager connectionStateIndexManager)
    : Command
{
    /// <inheritdoc />
    protected override int Execute(CommandContext context, CancellationToken ct)
    {
        connectionStateIndexManager.SetNewState(null);
        view.ShowDisconnected();
        return 0;
    }
}