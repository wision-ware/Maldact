using Maldact.Backend.Server.Streaming;

namespace Maldact.Backend.Diagnostics;


/// <summary>A snapshot of one streaming slot.</summary>
/// <param name="SessionPassId">ID of the access pass that owns the slot.</param>
/// <param name="RemoteEndpoint">IP address of the client.</param>
/// <param name="State">State of the slot.</param>
/// <param name="CachedResults">Number of results stored for the slot.</param>
/// <param name="Uptime">Time since the client connected. Keeps counting after it disconnects.</param>
public sealed record StreamDiagnostic(
    string SessionPassId,
    string RemoteEndpoint,
    SlotState State,
    long CachedResults,
    TimeSpan Uptime
);