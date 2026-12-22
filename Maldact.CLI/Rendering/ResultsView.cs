using Maldact.CLI.Common;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>results</c> commands.</summary>
public sealed class ResultsView(ITerminal terminal)
{
    /// <summary>Shows that the server is being contacted.</summary>
    public void ShowConnecting() =>
        terminal.Error.MarkupLine("[grey]Connecting to active server control channel...[/]");

    /// <summary>Shows that the request is being sent.</summary>
    public void ShowSending() => terminal.Error.MarkupLine("[grey]Sending request...[/]");

    /// <summary>Writes the results exactly as received, or a note to standard error if there are none.</summary>
    /// <param name="payload">The server's output.</param>
    public void ShowResults(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            terminal.Error.MarkupLine("[yellow]Empty response: No inference logs found matching your request.[/]");
            return;
        }
        terminal.WriteRaw(payload);
    }
}
