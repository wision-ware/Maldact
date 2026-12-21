using System.Collections.Immutable;

namespace Maldact.Backend.Diagnostics;

/// <summary>A snapshot of the server's streams and stored results.</summary>
/// <param name="ServerStartTime">When the server started.</param>
/// <param name="ActiveStreamingSessions">Number of streams currently receiving data.</param>
/// <param name="HangingRepositories">Number of result repositories without an active stream.</param>
/// <param name="TotalCachedResults">Number of results in memory, across all repositories.</param>
/// <param name="EstimatedMemoryUsageBytes">Rough memory used by the stored results.</param>
/// <param name="Sessions">Details of every slot that a client has connected to.</param>
public sealed record ServerDiagnosticMetrics(
    DateTimeOffset ServerStartTime,
    int ActiveStreamingSessions,
    int HangingRepositories,
    long TotalCachedResults,
    long EstimatedMemoryUsageBytes,
    IReadOnlyList<StreamDiagnostic> Sessions)
{
    /// <inheritdoc />
    /// <remarks>Compares <see cref="Sessions"/> element by element.</remarks>
    public bool Equals(ServerDiagnosticMetrics? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        
        return ServerStartTime.Equals(other.ServerStartTime) &&
               ActiveStreamingSessions == other.ActiveStreamingSessions &&
               HangingRepositories == other.HangingRepositories &&
               TotalCachedResults == other.TotalCachedResults &&
               EstimatedMemoryUsageBytes == other.EstimatedMemoryUsageBytes &&
               Sessions.SequenceEqual(other.Sessions);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(ServerStartTime);
        hash.Add(ActiveStreamingSessions);
        hash.Add(HangingRepositories);
        hash.Add(TotalCachedResults);
        hash.Add(EstimatedMemoryUsageBytes);
        
        foreach (var session in Sessions)
            hash.Add(session);
            
        return hash.ToHashCode();
    }
}