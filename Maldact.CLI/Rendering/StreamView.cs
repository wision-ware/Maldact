using Maldact.CLI.Common;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>stream</c> command.</summary>
public sealed class StreamView(ITerminal terminal)
{
    /// <summary>Shows that the server is being contacted.</summary>
    public void ShowConnecting() =>
        terminal.Error.MarkupLine("[grey]Establishing secure streaming channel...[/]");

    /// <summary>Shows that sending has started.</summary>
    /// <param name="inputName">Display name of the input.</param>
    public void ShowStarted(string inputName) =>
        terminal.Error.MarkupLine($"[green]Ingesting raw binary stream from {Markup.Escape(inputName)}...[/]");

    /// <summary>Shows that the input was empty, and the usual reason for it.</summary>
    public void ShowEmptyInput()
    {
        terminal.Error.MarkupLine("\n[bold red]✖ FATAL: Stream disconnected instantly with 0 bytes read.[/]");
        terminal.Error.MarkupLine("[bold yellow]Diagnostic Hint:[/] If you are piping binary data via Windows PowerShell (using '<' or '|'), the shell is likely corrupting or blocking the stream by interpreting it as text.");
        terminal.Error.MarkupLine("To fix this, either:");
        terminal.Error.MarkupLine("  1. Use the explicit file argument: [grey]maldact stream -f ./data.bin[/]");
        terminal.Error.MarkupLine("  2. Run the pipeline in a raw Bash/Unix environment.");
    }

    /// <summary>Shows that the input has ended.</summary>
    /// <param name="totalBytes">Number of bytes sent.</param>
    public void ShowFinished(long totalBytes) =>
        terminal.Error.MarkupLine($"\n[yellow]Stream source disconnected. Total bytes ingested:[/] [white]{totalBytes}[/]");

    /// <summary>Warns that the end of the input was not sent, because it isn't a complete value.</summary>
    /// <param name="byteCount">Number of bytes that were not sent.</param>
    public void ShowLeftoverBytes(int byteCount) =>
        terminal.Error.MarkupLine($"[bold yellow]Warning:[/] The input ended with an incomplete 32-bit value. Leftover bytes that were not sent: {byteCount}");

    /// <summary>Shows that everything was sent and the server is still working on it.</summary>
    public void ShowProcessing() =>
        terminal.Error.MarkupLine("[grey]Waiting for the server to process the data...[/]");

    /// <summary>Shows that the results are complete.</summary>
    public void ShowProcessed() =>
        terminal.Error.MarkupLine("[green]The server has processed all data.[/]");

    /// <summary>Shows that streaming was cancelled.</summary>
    public void ShowCancelled() =>
        terminal.Error.MarkupLine("\n[yellow]Streaming operation cancelled.[/]");
}
