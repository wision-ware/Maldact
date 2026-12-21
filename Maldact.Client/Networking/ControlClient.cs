using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Maldact.Client.Networking.ServerCommands;

namespace Maldact.Client.Networking;

/// <summary>A TLS connection to the server's control port.</summary>
/// <remarks>
/// Any server certificate is accepted, so the server's identity is not verified. Send only one command at a time.
/// </remarks>
internal sealed class ControlClient : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly SslStream _stream;
    private readonly StreamReader _reader;
    
    /// <summary>Host name or IP address of the server.</summary>
    public string ConnectedHost { get; }

    private ControlClient(TcpClient client, SslStream stream, string host)
    {
        _client = client;
        _stream = stream;
        ConnectedHost = host;
        
        _reader = new StreamReader(_stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
    }

    /// <summary>Connects to a server. The session still has to authenticate.</summary>
    /// <param name="host">Host name or IP address of the server.</param>
    /// <param name="port">The server's control port.</param>
    /// <param name="ct">Cancels connecting.</param>
    public static async Task<ControlClient> ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        var client = new TcpClient();
        
        try
        {
            await client.ConnectAsync(host, port, ct);
            var sslStream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false, TrustAllCertsCallback, null);
            
            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "MaldactServer",
                EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13
            }, ct);
            
            return new ControlClient(client, sslStream, host);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Sends a command and waits for the response.</summary>
    /// <param name="command">The command to send.</param>
    /// <param name="ct">Cancels the operation.</param>
    /// <exception cref="EndOfStreamException">The server closed the connection.</exception>
    public async Task<ServerResponse> SendCommandAsync(ServerCommand command, CancellationToken ct = default)
    {
        var bytes = command.GetBytes();
        await _stream.WriteAsync(bytes.AsMemory(), ct);
        
        var responseTextBuilder = new StringBuilder();
        var buffer = new char[4096];
        
        int charsRead = await _reader.ReadAsync(buffer, ct);
        if (charsRead == 0) throw new EndOfStreamException("The server unexpectedly closed the control stream.");
        
        responseTextBuilder.Append(buffer, 0, charsRead);
        
        if (responseTextBuilder.ToString().Contains("[PAYLOAD START]"))
        {
            while (!responseTextBuilder.ToString().Contains("[PAYLOAD END]"))
            {
                charsRead = await _reader.ReadAsync(buffer, ct);
                if (charsRead == 0) throw new EndOfStreamException("The server unexpectedly closed the control stream.");
                responseTextBuilder.Append(buffer, 0, charsRead);
            }
        }
        else
        {
            while (!responseTextBuilder.ToString().EndsWith("\n"))
            {
                charsRead = await _reader.ReadAsync(buffer, ct);
                if (charsRead == 0) throw new EndOfStreamException("The server unexpectedly closed the control stream.");
                responseTextBuilder.Append(buffer, 0, charsRead);
            }
        }
        
        return ServerResponse.Parse(responseTextBuilder.ToString());
    }
    
    // todo: replace with certificate pinning or OS trust store validation before production deployment
    private static bool TrustAllCertsCallback(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors) 
        => true;
    
    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _reader.Dispose();
        await _stream.DisposeAsync();
        _client.Dispose();
    }
}