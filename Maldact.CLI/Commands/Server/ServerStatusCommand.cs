using System.ComponentModel;
using System.Text.Json;
using Maldact.Backend.Diagnostics;
using Spectre.Console;
using Spectre.Console.Cli;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using SkiaSharp;

namespace Maldact.CLI.Commands.Server;

/// <summary>Arguments of <c>server status</c>.</summary>
public sealed class ServerStatusSettings : ConnectionSettings
{
    /// <summary>File to write the metrics to, as JSON, instead of showing them.</summary>
    [CommandOption("-o|--output")]
    [Description("Output target path to export raw plain JSON diagnostics metrics.")]
    public string? OutputJson { get; init; }
}

/// <summary>The <c>server status</c> command: shows or saves the connected server's metrics.</summary>
public sealed class ServerStatusCommand(ITerminal terminal, IConnectionResolver connectionResolver)
    : AsyncCommand<ServerStatusSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ServerStatusSettings settings, CancellationToken ct)
    {
        terminal.Error.MarkupLine("[green]Querying server runtime diagnostics snapshot...[/]");
        
        var connection = connectionResolver.GetRequiredConnection(settings);
        if (connection == null) return -1;

        await using var client = await MaldactClient.ConnectAsync(connection, ct);
        var response = await client.SendControlCommandAsync(new StatusServerCommand(), ct);

        string rawJsonPayload = (response.Payload ?? "{}");

        try
        {
            ServerDiagnosticMetrics metrics = DiagnosticMetricsSerializer.DeserializeFromString(rawJsonPayload);

            if (!settings.OutputJson.MakeSafeOrEmpty())
            {
                var directory = Path.GetDirectoryName(settings.OutputJson);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                byte[] optimizedBytes = DiagnosticMetricsSerializer.SerializeToUtf8Bytes(metrics);
                await File.WriteAllBytesAsync(settings.OutputJson!, optimizedBytes);
                
                terminal.Out.MarkupLine($"[bold green]✔ Diagnostics snapshot exported successfully to:[/] [white]{settings.OutputJson}[/]");
                return 0;
            }

            terminal.Out.Write(metrics.RenderDashboard());
            return 0;
        }
        catch (JsonException ex)
        {
            terminal.Error.MarkupLine("[bold red]Payload Error:[/] Received unparseable or corrupted payload from the server.");
            terminal.Error.MarkupLine($"[red]Error details:[/] {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            terminal.Error.MarkupLine("[bold red]Unexpected Error[/]");
            terminal.Error.MarkupLine($"[red]Error details:[/] {ex.Message}");
            return 1;
        }
    }
}

/// <summary>String helpers.</summary>
internal static class StringOptimizationExtensions
{
    /// <summary>Whether a string is <see langword="null"/>, empty, or only white space.</summary>
    public static bool MakeSafeOrEmpty(this string? value) => string.IsNullOrWhiteSpace(value);
}