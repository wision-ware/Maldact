using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>config</c> commands.</summary>
public sealed class ConfigView(ITerminal terminal)
{
    /// <summary>Shows the registered files and their state.</summary>
    /// <param name="files">The files, or <see langword="null"/> if there is no configuration index.</param>
    public void ShowFiles(IReadOnlyList<ConfigurationFileReport>? files)
    {
        if (files is null)
        {
            terminal.Error.MarkupLine("[bold yellow]⚠️ No configuration index file initialization recorded in the current environment context.[/]");
            return;
        }

        var table = new Table().Expand().Border(TableBorder.Rounded).BorderColor(Color.Grey);
        table.Title("[bold white]MALDACT SYSTEM CONFIGURATION SUMMARY[/]");
        table.AddColumn("[bold grey]Component Target[/]");
        table.AddColumn("[bold grey]File Path[/]");
        table.AddColumn("[bold grey]Status[/]");

        foreach (var file in files)
        {
            string path = Markup.Escape(file.Path ?? string.Empty);
            var (pathText, statusText) = file.State switch
            {
                ConfigurationFileState.Unset => ("[grey]Unallocated[/]", "[bold red]EMPTY[/]"),
                ConfigurationFileState.NotFound =>
                    ($"[grey]{Markup.Escape(Path.GetFileName(file.Path)!)}[/]", "[bold yellow]NOT FOUND[/]"),
                ConfigurationFileState.Valid => ($"[white]{path}[/]", "[bold green]VERIFIED[/]"),
                _ => ($"[white]{path}[/]", "[bold red]CORRUPT/INVALID[/]")
            };
            table.AddRow(file.Kind.GetLabel(), pathText, statusText);
        }

        terminal.Out.Write(table);
    }

    /// <summary>Shows a registered path, or an error if there is none.</summary>
    /// <param name="label">Name of the configuration.</param>
    /// <param name="path">The registered path.</param>
    public void ShowPath(string label, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            terminal.Error.MarkupLine($"[grey]{label}:[/] [bold red]No configuration target file indexed.[/]");
            return;
        }
        terminal.Out.MarkupLine($"[grey]{label} target path:[/] [bold white]{Markup.Escape(path)}[/]");
    }

    /// <summary>Confirms that a path was saved or removed.</summary>
    /// <param name="label">Name of the configuration.</param>
    /// <param name="cleared">Whether the path was removed.</param>
    public void ShowUpdated(string label, bool cleared)
    {
        string actionMessage = cleared ? "cleared from" : "assigned within";
        terminal.Out.MarkupLine($"[bold green]✔[/] [white]{label}[/] destination route has been successfully {actionMessage} the configuration index.");
    }
}
