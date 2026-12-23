using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Server.Streaming;

/// <summary>Accepts data connections and runs inference on them.</summary>
internal class StreamingManager
{
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<string, StreamingSlot> _pendingSessions = new();
    private readonly TcpListener _listener;
    private readonly IInferenceEngineFactory _inferenceFactory;
    private readonly X509Certificate2 _certificate;

    /// <summary>The port that data connections are accepted on.</summary>
    public int StreamingPort { get; }

    /// <summary>Creates a manager.</summary>
    /// <param name="listener">Listens for data connections. Must already be bound.</param>
    /// <param name="inferenceFactory">Creates an inference engine for each stream.</param>
    /// <param name="certificate">TLS certificate for the connections.</param>
    public StreamingManager(TcpListener listener, IInferenceEngineFactory inferenceFactory, X509Certificate2 certificate)
    {
        _listener = listener ?? throw new ArgumentNullException(nameof(listener));
        _inferenceFactory = inferenceFactory ?? throw new ArgumentNullException(nameof(inferenceFactory));
        _certificate = certificate ?? throw new ArgumentNullException(nameof(certificate));
        StreamingPort = ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Accepts connections until cancelled.</summary>
    /// <param name="ct">Stops the manager.</param>
    /// <returns>A task that completes when the manager has stopped.</returns>
    public Task StartAsync(CancellationToken ct) 
    {
        // started here, so that a port in use is reported to the caller
        _listener.Start();

        // ct isn't passed to Task.Run, so that the loop always runs and closes the listener
        return Task.Run(() => AcceptLoop(ct));
    }

    /// <summary>Registers a reserved slot, so that a client can connect to it.</summary>
    /// <param name="slot">The slot to register.</param>
    /// <returns>The token that the client must send to connect.</returns>
    public string RegisterPendingStream(StreamingSlot slot)
    {
        if (slot == null) throw new ArgumentNullException(nameof(slot));
        
        var token = Guid.NewGuid().ToString();
        _pendingSessions[token] = slot;
        return token;
    }

    /// <summary>Accepts connections until cancelled.</summary>
    private async Task AcceptLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(ct);
                    
                    _ = HandleStreamClientSafe(client, ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception)
                {
                    // keep accepting other clients
                }
            }
        }
        finally
        {
            _listener.Stop();
        }
    }

    /// <summary>
    /// Serves a data connection. Errors only close that connection. The TLS handshake and stream header must arrive
    /// within 10 seconds.
    /// </summary>
    private async Task HandleStreamClientSafe(TcpClient client, CancellationToken ct)
    {
        using var _ = client;

        try
        {
            await using var sslStream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
            
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = _certificate,
                ClientCertificateRequired = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, timeoutCts.Token);
            
            var (token, t0) = await ReadHead(sslStream, timeoutCts.Token);
            
            if (_pendingSessions.TryRemove(token, out var slot))
            {
                var inferenceEngine = _inferenceFactory.Create(t0);
                var receiver = new StreamingReceiver(sslStream, inferenceEngine, slot.Repository);
                
                var remoteIpEndPoint = client.Client.RemoteEndPoint as IPEndPoint 
                    ?? throw new InvalidOperationException("No available remote endpoint.");
                
                if (slot.TryActivate(remoteIpEndPoint.Address.ToString()))
                {
                    string? error = null;
                    try 
                    { 
                        await receiver.RunAsync(ct); 

                        // the receiver also returns normally when it is cancelled
                        if (ct.IsCancellationRequested) error = "The server was stopped before it processed all data.";
                    }
                    catch (Exception ex)
                    {
                        error = $"Processing the data failed: {ex.Message.ReplaceLineEndings(" ")}";
                    }
                    finally 
                    { 
                        slot.Deactivate(); 
                    }

                    // sent after the slot is free, so that the client can start a new stream at once
                    await SendResponseAsync(sslStream, error);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // handshake timeout or server shutdown
        }
        catch (Exception)
        {
            // failed TLS handshake or lost connection
        }
    }

    /// <summary>Tells the client that all data has been processed, or why not.</summary>
    /// <param name="stream">The data connection.</param>
    /// <param name="error">What went wrong, or <see langword="null"/> if all results are saved.</param>
    private static async Task SendResponseAsync(Stream stream, string? error)
    {
        // not cancelled with the server, so that clients also learn about a shutdown
        using var timeout = new CancellationTokenSource(ResponseTimeout);
        string response = error is null ? "OK\n" : $"ERROR: {error}\n";
        await stream.WriteAsync(Encoding.UTF8.GetBytes(response), timeout.Token);

        if (error is null) return;

        // closing while data is still arriving resets the connection, and the client could lose the response
        var ignored = new byte[64 * 1024];
        while (await stream.ReadAsync(ignored, timeout.Token) > 0) { }
    }

    /// <summary>Reads the header at the start of a data connection.</summary>
    /// <returns>The token of the reserved slot and the time of the first frame.</returns>
    private static async Task<(string token, StreamTime t0)> ReadHead(Stream stream, CancellationToken ct)
    {
        var buffer = new byte[32];
        await stream.ReadExactlyAsync(buffer, ct);
        
        var streamHead = new StreamHeader(buffer);
        return (streamHead.Token.ToString(), streamHead.T0);
    }
}