namespace Maldact.Core.Server.Authentication;

/// <summary>An access key. <see cref="ToString"/> hides the value, so that keys do not end up in logs.</summary>
/// <param name="Value">The key.</param>
public sealed record AuthToken(string Value)
{
    /// <inheritdoc />
    public override string ToString() => "[REDACTED_AUTH_TOKEN]";
}