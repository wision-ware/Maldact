namespace Maldact.Core.Server.Authentication;

/// <summary>
/// Identifies an authenticated key and its role. Each configured key has one pass, shared by all sessions that use
/// the key.
/// </summary>
public sealed class AccessPass : IEquatable<AccessPass>
{
    /// <summary>What the holder of a pass may do. Only <see cref="Admin"/> can stop the server.</summary>
    public enum Role
    {
        User,
        Admin
    }

    /// <summary>Unique ID of a pass.</summary>
    public readonly record struct PassId(string Value);

    /// <summary>Creates a pass with a new ID.</summary>
    /// <param name="role">The role to grant.</param>
    public AccessPass(Role role)
    {
        AccessRole = role;
        Id = new PassId(Guid.NewGuid().ToString());
    }
    
    /// <summary>The role of the pass.</summary>
    public Role AccessRole { get; }

    /// <summary>The ID of the pass.</summary>
    public PassId Id { get; }

    /// <inheritdoc />
    public bool Equals(AccessPass? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return Id.Equals(other.Id);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => ReferenceEquals(this, obj) || obj is AccessPass other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => Id.GetHashCode();
}