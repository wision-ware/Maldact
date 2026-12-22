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
    /// <param name="filePath">The file being sent, or <see langword="null"/> for standard input.</param>
    public void ShowStarted(string? filePath)
    {
        string sourceName = filePath != null ? $"file '{Markup.Escape(filePath)}'" : "stdin";
        terminal.Error.MarkupLine($"[green]Ingesting raw binary stream from {sourceName}...[/]");
    }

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
    /// <param name="totalBytes">Number of bytes read.</param>
    public void ShowFinished(long totalBytes) =>
        terminal.Error.MarkupLine($"\n[yellow]Stream source disconnected. Total bytes ingested:[/] [white]{totalBytes}[/]");

    /// <summary>Shows that streaming was cancelled.</summary>
    public void ShowCancelled() =>
        terminal.Error.MarkupLine("\n[yellow]Streaming operation cancelled.[/]");
}
