using Maldact.CLI.Common;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>connect</c> and <c>disconnect</c> commands.</summary>
public sealed class ConnectionView(ITerminal terminal)
{
    /// <summary>Shows that the server is being contacted.</summary>
    public void ShowConnecting(string host, int port) =>
        terminal.Error.MarkupLine($"[grey]Attempting to connect to {Markup.Escape(host)}:{port}...[/]");

    /// <summary>Confirms that the connection works and was saved.</summary>
    public void ShowConnected() =>
        terminal.Out.MarkupLine("[bold green]✔ Connection verified and saved successfully.[/]");

    /// <summary>Confirms that the saved connection was deleted.</summary>
    public void ShowDisconnected() =>
        terminal.Out.MarkupLine("[bold green]✔ Successfully disconnected from the active server gateway profile.[/]");
}
