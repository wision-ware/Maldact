using Spectre.Console.Cli;
using System.Net.Sockets;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Streaming;
using Maldact.Core.Results;

namespace Maldact.CLI.Commands.Stream;

/// <summary>Arguments of <c>stream</c>.</summary>
public sealed class StreamSettings : ConnectionSettings
{
    /// <summary>
    /// Time of the first frame: a date and time, or an offset in milliseconds. Defaults to the current time.
    /// </summary>
    [CommandOption("-t")] 
    public string? InitialTime { get; init; }
    
    /// <summary>File to stream instead of standard input.</summary>
    [CommandOption("-f|--file")] 
    public string? FilePath { get; init; }
}

/// <summary>The <c>stream</c> command: sends raw 32-bit floats from a file or standard input to the server.</summary>
public sealed class StreamCommand(
    StreamView view,
    IConnectionResolver connectionResolver,
    IServerConnector connector,
    IStreamInputSource inputSource) : AsyncCommand<StreamSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, StreamSettings settings, CancellationToken ct)
    {
        var state = connectionResolver.GetRequiredConnection(settings);

        var t0 = settings.InitialTime != null 
            ? new StreamTime(settings.InitialTime) 
            : new StreamTime(DateTime.UtcNow);

        // opened first, because reserving the stream discards the previous results
        await using var input = inputSource.Open(settings.FilePath);
            
        view.ShowConnecting();
        await using var client = await connector.ConnectAsync(state, ct);
        await OpenStreamAsync(client, t0, state, ct);
            
        view.ShowStarted(input.DisplayName);

        var reader = new FloatStreamReader(input.Data);
        long bytesSent;
        try
        {
            bytesSent = await client.SendAllAsync(reader, ct);
        }
        catch (OperationCanceledException)
        {
            view.ShowCancelled();
            return 0;
        }
        catch (Exception ex)
        {
            throw new CliException("Unexpected Error during streaming", details: ex.Message);
        }

        if (bytesSent == 0)
        {
            if (reader.LeftoverByteCount > 0)
            {
                throw new CliException("Input Error",
                    $"The input has no complete 32-bit value, so nothing was sent. Bytes read: {reader.LeftoverByteCount}");
            }

            view.ShowEmptyInput();
            return ErrorHandler.FailureExitCode;
        }

        view.ShowFinished(bytesSent);
        if (reader.LeftoverByteCount > 0) view.ShowLeftoverBytes(reader.LeftoverByteCount);

        view.ShowProcessing();
        try
        {
            await client.FinishStreamAsync(ct);
        }
        catch (OperationCanceledException)
        {
            view.ShowCancelled();
            return 0;
        }
        catch (InvalidOperationException ex)
        {
            throw new CliException("Server Error", ex.Message);
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new CliException("Connection Error",
                "The connection ended before the server confirmed that it processed all data. Some results may be missing.",
                ex.Message);
        }

        view.ShowProcessed();
        return 0;
    }

    private static async Task OpenStreamAsync(
        MaldactClient client, StreamTime t0, ConnectionStateIndex connection, CancellationToken ct)
    {
        try
        {
            await client.ConnectStreamChannelAsync(t0, ct);
        }
        catch (InvalidOperationException ex)
        {
            throw new CliException("Server Error", ex.Message);
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new CliException("Network Error", $"Could not reach the server at {connection.Host}:{connection.Port}.");
        }
    }
}
