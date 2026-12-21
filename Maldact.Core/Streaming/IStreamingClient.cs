namespace Maldact.Core.Streaming;

/// <summary>A client that sends data to a streaming server. Not implemented or used yet.</summary>
public interface IStreamingClient
{
    Task ConnectAsync(string host, int port, string? token = null);
    Task DisconnectAsync();
    Task SendAsync(float[] data);
    bool IsConnected { get; }
}