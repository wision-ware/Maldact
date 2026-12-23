using System.Buffers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Maldact.Core.Streaming;

namespace Maldact.Client.Networking;

/// <summary>A TLS connection to the server's streaming port.</summary>
/// <remarks>Any server certificate is accepted, so the server's identity is not verified.</remarks>
internal sealed class Streamer : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly SslStream _stream;

    private Streamer(TcpClient client, SslStream stream)
    {
        _client = client;
        _stream = stream;
    }

    /// <summary>Connects to a server and sends the stream header.</summary>
    /// <param name="host">Host name or IP address of the server.</param>
    /// <param name="port">The server's streaming port.</param>
    /// <param name="streamHeader">The token of the reserved stream and the time of its first frame.</param>
    /// <param name="ct">Cancels connecting.</param>
    public static async Task<Streamer> ConnectAsync(string host, int port, StreamHeader streamHeader, CancellationToken ct = default)
    {
        var client = new TcpClient();
        
        try
        {
            await client.ConnectAsync(host, port, ct);
            EnableKeepAlive(client.Client);
            
            var sslStream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false, TrustAllCertsCallback, null);
            
            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "MaldactServer",
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, ct);
            
            var streamer = new Streamer(client, sslStream);
            var message = streamHeader.ToBytes();
            
            await streamer._stream.WriteAsync(message.AsMemory(), ct);
            return streamer;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Sends values as 32-bit floats.</summary>
    /// <param name="data">Feature values, one frame after another.</param>
    /// <param name="ct">Cancels sending.</param>
    public async Task SendAsync(float[] data, CancellationToken ct = default)
    {
        if (data == null || data.Length == 0) return;

        int byteCount = data.Length * sizeof(float);
        
        byte[] buffer = ArrayPool<byte>.Shared.Rent(byteCount);
        
        try
        {
            Buffer.BlockCopy(data, 0, buffer, 0, byteCount);
            
            await _stream.WriteAsync(buffer.AsMemory(0, byteCount), ct);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
    
    /// <summary>Tells the server that the data is complete and waits until it has been processed.</summary>
    /// <param name="ct">Cancels waiting.</param>
    /// <returns>The server's response, which can be an error.</returns>
    /// <exception cref="EndOfStreamException">The server closed the connection without a response.</exception>
    public async Task<ServerResponse> FinishAsync(CancellationToken ct = default)
    {
        // Ends only the TLS data. Windows drops a TCP connection that stays half-closed for about two minutes, but
        // processing can take longer.
        await _stream.ShutdownAsync().WaitAsync(ct);

        using var reader = new StreamReader(_stream, Encoding.UTF8, leaveOpen: true);
        string? line = await reader.ReadLineAsync(ct);
        
        return string.IsNullOrWhiteSpace(line)
            ? throw new EndOfStreamException("The server closed the connection without confirming that it processed the data.")
            : ServerResponse.Parse(line);
    }

    /// <summary>
    /// Makes the system check about every 30 seconds that the server's machine still answers, because waiting for the
    /// response has no time limit.
    /// </summary>
    private static void EnableKeepAlive(Socket socket)
    {
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 30);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 5);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 5);
    }
    
    // todo: switch to target-pinned signature matching or validation store mapping for production
    private static bool TrustAllCertsCallback(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors) 
        => true;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync();
        _client.Dispose();
    }
}