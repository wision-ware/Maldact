using Spectre.Console.Cli;
using System.Net.Sockets;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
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
    private const int TargetBufferBytes = 64 * 1024; 
    
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, StreamSettings settings, CancellationToken ct)
    {
        var state = connectionResolver.GetRequiredConnection(settings);

        var t0 = settings.InitialTime != null 
            ? new StreamTime(settings.InitialTime) 
            : new StreamTime(DateTime.UtcNow);
            
        view.ShowConnecting();
        await using var client = await connector.ConnectAsync(state, ct);
        await OpenStreamAsync(client, t0, state, ct);

        await using var stdin = inputSource.Open(settings.FilePath);
            
        view.ShowStarted(settings.FilePath);

        byte[] byteBuffer = new byte[TargetBufferBytes];
        float[] floatBuffer = new float[TargetBufferBytes/sizeof(float)];

        long totalBytesIngested = 0;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                int bytesRead = 0;
                while (bytesRead < TargetBufferBytes)
                {
                    int read = await stdin.ReadAsync(byteBuffer.AsMemory(bytesRead, TargetBufferBytes - bytesRead), ct);
                    
                    if (read == 0) 
                    {
                        if (totalBytesIngested == 0 && bytesRead == 0)
                        {
                            view.ShowEmptyInput();
                            return ErrorHandler.FailureExitCode;
                        }
                        
                        if (bytesRead > 0)
                        {
                            int validFloats = bytesRead / sizeof(float);
                            float[] finalBuffer = new float[validFloats];
                            Buffer.BlockCopy(byteBuffer, 0, finalBuffer, 0, bytesRead);
                            
                            await client.SendDataAsync(finalBuffer, ct);
                        }
                        
                        view.ShowFinished(totalBytesIngested);
                        await Task.Delay(500, CancellationToken.None);
                        return 0; 
                    }
                    
                    bytesRead += read;
                    totalBytesIngested += read;
                }

                Buffer.BlockCopy(byteBuffer, 0, floatBuffer, 0, TargetBufferBytes);
                await client.SendDataAsync(floatBuffer, ct);
            }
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
