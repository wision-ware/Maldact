using Maldact.Backend.Diagnostics;
using Maldact.CLI.Commands.Status;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>status</c> command.</summary>
public sealed class StatusView(ITerminal terminal)
{
    /// <summary>Shows the configuration files, the connection, and the server's metrics if there are any.</summary>
    /// <param name="files">The files, or <see langword="null"/> if there is no configuration index.</param>
    /// <param name="connection">The connection, or <see langword="null"/> if there is none.</param>
    /// <param name="probe">Result of contacting the server, or <see langword="null"/> if there is no connection.</param>
    public void Show(IReadOnlyList<ConfigurationFileReport>? files, ConnectionStateIndex? connection, ServerProbe? probe)
    {
        var masterLayoutGrid = new Grid().AddColumns(2).Expand();
        masterLayoutGrid.AddRow(
            new Panel(CreateConfigurationTable(files)).Header("[bold white] Local Configuration Index [/]").BorderColor(Color.Grey27),
            new Panel(CreateConnectionTable(connection, probe)).Header("[bold white] Server Connection [/]").BorderColor(Color.Grey27)
        );

        var mainContainer = new Table().Expand().Border(TableBorder.Rounded).BorderColor(Color.Grey);
        mainContainer.Title("[bold white]MALDACT WORKSPACE STATUS[/]");
        mainContainer.AddColumn(new TableColumn("").Centered());
        mainContainer.HideHeaders();
        mainContainer.AddRow(masterLayoutGrid);

        terminal.Out.Write(mainContainer);

        if (probe?.Metrics is { } metrics)
        {
            terminal.Out.WriteLine();
            terminal.Out.Write(metrics.RenderDashboard());
        }
    }

    private static Table CreateConfigurationTable(IReadOnlyList<ConfigurationFileReport>? files)
    {
        var table = new Table().NoBorder().HideHeaders().AddColumns("", "").Expand();
        if (files is null)
        {
            table.AddRow("[yellow]No active configuration index file found on disk.[/]", "");
            return table;
        }

        foreach (var file in files)
        {
            string fileName = Markup.Escape(Path.GetFileName(file.Path) ?? string.Empty);
            table.AddRow($"[grey]{file.Kind.GetLabel()}:[/]", file.State switch
            {
                ConfigurationFileState.Unset => "[bold red]UNSET[/]",
                ConfigurationFileState.NotFound => "[bold yellow]FILE NOT FOUND[/]",
                ConfigurationFileState.Valid => $"[bold green]OK[/] [grey]({fileName})[/]",
                _ => $"[bold red]CORRUPT[/] [grey]({fileName})[/]"
            });
        }
        return table;
    }

    private static Table CreateConnectionTable(ConnectionStateIndex? connection, ServerProbe? probe)
    {
        var table = new Table().NoBorder().HideHeaders().AddColumns("", "").Expand();
        if (connection is null || probe is null)
        {
            table.AddRow("[grey]Session Status:[/]", "[bold yellow]DISCONNECTED (No configuration found)[/]");
            table.AddRow("[grey]Target Endpoint:[/]", "[grey]Unallocated[/]");
            return table;
        }

        string rawToken = connection.AuthToken?.Value ?? string.Empty;
        string maskedToken = rawToken.Length > 8 ? $"***...{rawToken[^6..]}" : "********";

        table.AddRow("[grey]Target Endpoint:[/]", $"[white]{Markup.Escape(connection.Host)}:{connection.Port}[/]");
        table.AddRow("[grey]Access Signature:[/]", $"[grey]{Markup.Escape(maskedToken)}[/]");

        if (probe.Authenticated)
        {
            table.AddRow("[grey]Session Status:[/]", "[bold green]ONLINE (Authenticated successfully)[/]");
        }

        string? failure = probe.Failure switch
        {
            ProbeFailure.None => null,
            ProbeFailure.Unauthorized => "[bold red]UNAUTHORIZED (Access key rejected by host)[/]",
            ProbeFailure.Unreachable => "[bold red]UNREACHABLE (Network link down or port closed)[/]",
            _ => $"[bold red]FAULTED ({Markup.Escape(probe.ErrorMessage ?? string.Empty)})[/]"
        };
        if (failure is not null) table.AddRow("[grey]Session Status:[/]", failure);

        return table;
    }
}
