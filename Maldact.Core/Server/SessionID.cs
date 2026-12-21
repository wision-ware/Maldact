namespace Maldact.Core.Server;

/// <summary>Identifies a client session. IDs are unique within the server process.</summary>
public sealed class SessionId : IEquatable<SessionId>
{
    private static long _nextId;
    
    /// <summary>The numeric ID.</summary>
    public long Value { get; }

    /// <summary>Creates the next ID. Safe to call from several threads.</summary>
    public SessionId()
    {
        Value = Interlocked.Increment(ref _nextId);
    }

    /// <inheritdoc />
    public bool Equals(SessionId? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return Value == other.Value;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => ReferenceEquals(this, obj) || obj is SessionId other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Value.GetHashCode();
}