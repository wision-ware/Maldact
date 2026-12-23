namespace Maldact.CLI.Common;

/// <summary>Opened data for the <c>stream</c> command.</summary>
/// <param name="data">The bytes to send. Disposed together with this object.</param>
/// <param name="displayName">What the user is told that the data comes from.</param>
public sealed class StreamInput(Stream data, string displayName) : IAsyncDisposable
{
    /// <summary>The bytes to send.</summary>
    public Stream Data { get; } = data;

    /// <summary>What the user is told that the data comes from.</summary>
    public string DisplayName { get; } = displayName;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => Data.DisposeAsync();
}
