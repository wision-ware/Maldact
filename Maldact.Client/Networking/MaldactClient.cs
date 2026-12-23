using System.Net.NetworkInformation;
using System.Security.Authentication;
using Maldact.Client.Indexing;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Client.Streaming;
using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;
using Maldact.Core.Streaming;

namespace Maldact.Client.Networking;

/// <summary>Client for a Maldact server. Sends commands and streams data.</summary>
/// <remarks>Any server certificate is accepted, so the server's identity is not verified.</remarks>
public sealed class MaldactClient : IAsyncDisposable
{
    private readonly ControlClient _controlClient;
    private readonly AuthToken _authToken;
    
    private Streamer? _streamer;

    private MaldactClient(ControlClient controlClient, AuthToken token)
    {
        _controlClient = controlClient ?? throw new ArgumentNullException(nameof(controlClient));
        _authToken = token;
    }

    /// <summary>Connects to a server and logs in.</summary>
    /// <param name="stateIndex">The server's address and the access key.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <exception cref="AuthenticationException">The server rejected the access key.</exception>
    public static async Task<MaldactClient> ConnectAsync(ConnectionStateIndex stateIndex, CancellationToken ct = default)
    {
        var control = await ControlClient.ConnectAsync(stateIndex.Host, stateIndex.Port, ct);
        
        try
        {
            var client = new MaldactClient(control, stateIndex.AuthToken);
            
            var result = await client.SendControlCommandAsync(new AuthenticateServerCommand(stateIndex.AuthToken), ct);
            
            if (result.Type == ResponseType.Ok) 
            {
                return client;
            }
            
            throw new AuthenticationException("Couldn't authenticate! Possibly incorrect or unauthorized key.");
        }
        catch
        {
            await control.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Reserves a stream on the server and opens the data connection. Starting a stream discards the results of the
    /// previous one with the same key.
    /// </summary>
    /// <param name="t0">Time of the first frame.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <exception cref="InvalidOperationException">
    /// This client already has a stream, or the server refused to start one.
    /// </exception>
    /// <exception cref="InvalidDataException">The server sent an invalid token.</exception>
    public async Task ConnectStreamChannelAsync(StreamTime t0, CancellationToken ct = default)
    {
        if (_streamer != null)
        {
            throw new InvalidOperationException("A streaming channel is already connected and active for this client.");
        }

        var streamResponse = await _controlClient.SendCommandAsync(new StreamServerCommand(), ct);
        
        if (streamResponse.Type == ResponseType.StreamReady && 
            streamResponse.Port.HasValue && 
            !string.IsNullOrWhiteSpace(streamResponse.ConnectionToken))
        {
            if (!Guid.TryParse(streamResponse.ConnectionToken, out var tokenGuid))
            {
                throw new InvalidDataException("The server provided a malformed or unrecognized connection token format.");
            }

            var header = new StreamHeader(tokenGuid, t0);
            
            _streamer = await Streamer.ConnectAsync(_controlClient.ConnectedHost, streamResponse.Port.Value, header, ct);
        }
        else
        {
            throw new InvalidOperationException($"Failed to establish stream routing. Server responded with: {streamResponse.Type} - {streamResponse.Message}");
        }
    }

    /// <summary>Sends a command and waits for the response.</summary>
    /// <param name="command">The command to send.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <returns>The server's response, which can be an error.</returns>
    public async Task<ServerResponse> SendControlCommandAsync(ServerCommand command, CancellationToken ct = default)
    {
        return await _controlClient.SendCommandAsync(command, ct);
    }

    /// <summary>Sends values to the open stream.</summary>
    /// <param name="data">Feature values, one frame after another.</param>
    /// <param name="ct">Cancels sending.</param>
    /// <exception cref="InvalidOperationException">
    /// <see cref="ConnectStreamChannelAsync"/> has not been called.
    /// </exception>
    public Task SendDataAsync(float[] data, CancellationToken ct = default)
    {
        if (_streamer is null) 
        {
            throw new InvalidOperationException(
                "Cannot send data: No active streaming channel connection. Call ConnectStreamChannelAsync first.");
        }
        
        return _streamer.SendAsync(data, ct);
    }

    /// <summary>Sends all remaining values of a reader to the open stream, one block at a time.</summary>
    /// <param name="reader">The values to send.</param>
    /// <param name="ct">Cancels reading and sending.</param>
    /// <returns>The number of bytes sent.</returns>
    /// <exception cref="InvalidOperationException">
    /// <see cref="ConnectStreamChannelAsync"/> has not been called.
    /// </exception>
    public async Task<long> SendAllAsync(FloatStreamReader reader, CancellationToken ct = default)
    {
        long bytesSent = 0;
        await foreach (float[] block in reader.ReadBlocksAsync(ct))
        {
            await SendDataAsync(block, ct);
            bytesSent += block.Length * sizeof(float);
        }

        return bytesSent;
    }

    /// <summary>
    /// Ends the open stream and waits until the server has processed all data and saved the results. No more data can be
    /// sent afterwards. Without this call, the server can lose the data that it hasn't processed yet.
    /// </summary>
    /// <param name="ct">Cancels waiting.</param>
    /// <exception cref="InvalidOperationException">
    /// <see cref="ConnectStreamChannelAsync"/> has not been called, or the server failed to process the data.
    /// </exception>
    /// <exception cref="IOException">The connection was lost before the server confirmed the end.</exception>
    public async Task FinishStreamAsync(CancellationToken ct = default)
    {
        if (_streamer is null)
        {
            throw new InvalidOperationException("There is no stream to finish. Call ConnectStreamChannelAsync first.");
        }

        var response = await _streamer.FinishAsync(ct);
        if (response.Type != ResponseType.Ok) throw new InvalidOperationException(response.Message);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _controlClient.DisposeAsync();
        
        if (_streamer != null) 
        {
            await _streamer.DisposeAsync();
        }
    }
}