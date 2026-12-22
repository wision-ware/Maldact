using Maldact.Backend.Diagnostics;
using Maldact.CLI.Commands.Server;
using Maldact.CLI.Common;
using Spectre.Console;

namespace Maldact.CLI.Rendering;

/// <summary>Output of the <c>server</c> commands, including the live dashboard.</summary>
public sealed class ServerView(ITerminal terminal)
{
    /// <summary>Shows a spinner while a server is prepared.</summary>
    /// <param name="artifactPath">The deployment artifact being loaded.</param>
    /// <param name="work">Prepares the server and reports its steps.</param>
    /// <returns>The result of <paramref name="work"/>.</returns>
    public Task<T> ShowStartingAsync<T>(string artifactPath, Func<IProgress<ServerStartStep>, Task<T>> work) =>
        terminal.Error.Status()
            .Spinner(Spinner.Known.Dots)
            .SpinnerStyle(Style.Parse("yellow bold"))
            .StartAsync("Starting Maldact server...", ctx =>
                work(new SynchronousProgress<ServerStartStep>(step => ctx.Status(step switch
                {
                    ServerStartStep.LoadingConfiguration => "Loading server configuration...",
                    ServerStartStep.LoadingCertificate => "Loading SSL certificate...",
                    ServerStartStep.LoadingArtifact =>
                        $"Loading deployment artifact zip: {Markup.Escape(Path.GetFileName(artifactPath))}...",
                    ServerStartStep.CreatingInferenceEngine => "Initializing inference engine...",
                    ServerStartStep.BindingListeners => "Binding TCP listeners...",
                    _ => throw new ArgumentOutOfRangeException(nameof(step))
                }))));

    /// <summary>Shows that the server is running.</summary>
    /// <param name="port">The control port.</param>
    public void ShowRunning(int port) =>
        terminal.Out.MarkupLine($"[bold green]✔ Server running on port[/] [yellow]{port}[/][bold green]." +
                                $"[/] Press [yellow]'Q'[/] to stop.\n");

    /// <summary>Shows a live dashboard until the user presses Q or Ctrl+C.</summary>
    /// <param name="getMetrics">Gets the current metrics.</param>
    /// <param name="shouldClose">Whether to close the dashboard without a key press.</param>
    public Task ShowDashboardAsync(Func<ServerDiagnosticMetrics> getMetrics, Func<bool> shouldClose) =>
        terminal.Out.Live(getMetrics().RenderDashboard())
            .StartAsync(async ctx =>
            {
                while (!shouldClose())
                {
                    ctx.UpdateTarget(getMetrics().RenderDashboard());

                    if (!Console.IsInputRedirected && Console.KeyAvailable)
                    {
                        var keyInfo = Console.ReadKey(intercept: true);
                        if (keyInfo.Key == ConsoleKey.Q || 
                           keyInfo is { Modifiers: ConsoleModifiers.Control, Key: ConsoleKey.C })
                        {
                            break;
                        }
                    }

                    await Task.Delay(250);
                }
            });

    /// <summary>
    /// Shows why the server is about to stop. Asks for confirmation, unless an admin stopped it or nobody can answer.
    /// </summary>
    /// <param name="stoppedRemotely">Whether an admin stopped the server.</param>
    /// <returns>Whether to stop the server.</returns>
    public async Task<bool> ConfirmShutdownAsync(bool stoppedRemotely)
    {
        terminal.Error.MarkupLine("\n[bold red]Shutdown requested.[/]");

        if (stoppedRemotely)
        {
            terminal.Error.MarkupLine("\n[bold red]Remote shutdown command received.[/]");
            return true;
        }

        if (Console.IsInputRedirected) return true;

        bool confirmed = await terminal.Error.ConfirmAsync(
            "Are you sure you want to stop the server? Unsaved cached data will be lost.", 
            defaultValue: false);
        if (!confirmed) terminal.Error.MarkupLine("[grey]Resuming dashboard...[/]");
        return confirmed;
    }

    /// <summary>Shows that the server is stopping.</summary>
    public void ShowStopping() => terminal.Error.MarkupLine("[grey]Stopping background services...[/]");

    /// <summary>Confirms that the server has stopped.</summary>
    public void ShowStopped() => terminal.Out.MarkupLine("[bold green]Server stopped safely.[/]");

    /// <summary>Shows that the metrics are being requested.</summary>
    public void ShowQueryingStatus() =>
        terminal.Error.MarkupLine("[green]Querying server runtime diagnostics snapshot...[/]");

    /// <summary>Shows the metrics once.</summary>
    /// <param name="metrics">The metrics to show.</param>
    public void ShowStatus(ServerDiagnosticMetrics metrics) => terminal.Out.Write(metrics.RenderDashboard());

    /// <summary>Shows where the metrics were saved.</summary>
    /// <param name="path">Path of the file.</param>
    public void ShowStatusSaved(string path) =>
        terminal.Out.MarkupLine($"[bold green]✔ Diagnostics snapshot exported successfully to:[/] [white]{Markup.Escape(path)}[/]");

    /// <summary>Shows that a remote server is being contacted to stop it.</summary>
    public void ShowConnecting() => terminal.Error.MarkupLine("[grey]Connecting to server control channel...[/]");

    /// <summary>Shows that the stop command is being sent.</summary>
    public void ShowSendingStop() => terminal.Error.MarkupLine("[grey]Sending stop command to the server...[/]");

    /// <summary>Confirms that a remote server was stopped.</summary>
    public void ShowStopSent() => terminal.Out.MarkupLine("[bold green]✔ Server stop command completed successfully.[/]");
}
