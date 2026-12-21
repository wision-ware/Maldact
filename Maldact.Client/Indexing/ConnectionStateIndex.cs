using Maldact.Core.Server.Authentication;

namespace Maldact.Client.Indexing;

/// <summary>The address of a server and the key to log in with.</summary>
public sealed record ConnectionStateIndex
{
    /// <summary>Host name or IP address of the server.</summary>
    public required string Host { get; init; }

    /// <summary>The server's control port.</summary>
    public required int Port { get; init; }

    /// <summary>The access key.</summary>
    public required AuthToken AuthToken { get; init; }
}