using Maldact.CLI.Common;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>dataset</c> commands.</summary>
public sealed class DatasetView(ITerminal terminal)
{
    /// <summary>Shows a spinner while a dataset is processed.</summary>
    /// <param name="maxParallelism">Number of recordings processed at once.</param>
    /// <param name="work">Processes the dataset.</param>
    public Task ShowProcessingAsync(int maxParallelism, Func<Task> work) =>
        terminal.Error.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("green bold"))
            .StartAsync(
                $"Processing dataset files using multi-threaded execution pools (Threads: {maxParallelism})...",
                _ => work());

    /// <summary>Shows where the processed dataset was written.</summary>
    /// <param name="targetDirectory">The output directory.</param>
    public void ShowProcessed(string targetDirectory)
    {
        terminal.Out.MarkupLine("[bold green]✔ Dataset compilation completed successfully.[/]");
        terminal.Out.MarkupLine($"[grey]Outputs written to target environment folder:[/] [white]{Markup.Escape(targetDirectory)}[/]");
    }
}
