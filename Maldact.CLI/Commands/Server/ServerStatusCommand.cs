using System.ComponentModel;
using System.Text.Json;
using Maldact.Backend.Diagnostics;
using Spectre.Console.Cli;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;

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
public sealed class ServerStatusCommand(
    ServerView view,
    IConnectionResolver connectionResolver,
    IServerConnector connector) : AsyncCommand<ServerStatusSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ServerStatusSettings settings, CancellationToken ct)
    {
        view.ShowQueryingStatus();
        
        var connection = connectionResolver.GetRequiredConnection(settings);

        await using var client = await connector.ConnectAsync(connection, ct);
        var metrics = await GetMetricsAsync(client, ct);

        if (settings.OutputJson.MakeSafeOrEmpty())
        {
            view.ShowStatus(metrics);
            return 0;
        }

        var directory = Path.GetDirectoryName(settings.OutputJson);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        byte[] optimizedBytes = DiagnosticMetricsSerializer.SerializeToUtf8Bytes(metrics);
        await File.WriteAllBytesAsync(settings.OutputJson!, optimizedBytes);
        
        view.ShowStatusSaved(settings.OutputJson!);
        return 0;
    }

    private static async Task<ServerDiagnosticMetrics> GetMetricsAsync(MaldactClient client, CancellationToken ct)
    {
        try
        {
            var response = await client.SendControlCommandAsync(new StatusServerCommand(), ct);
            return DiagnosticMetricsSerializer.DeserializeFromString(response.Payload ?? "{}");
        }
        catch (JsonException ex)
        {
            throw new CliException("Payload Error", "Received unparseable or corrupted payload from the server.", ex.Message);
        }
        catch (IOException ex)
        {
            throw CliException.ConnectionLost(ex);
        }
    }
}

/// <summary>String helpers.</summary>
internal static class StringOptimizationExtensions
{
    /// <summary>Whether a string is <see langword="null"/>, empty, or only white space.</summary>
    public static bool MakeSafeOrEmpty(this string? value) => string.IsNullOrWhiteSpace(value);
}
