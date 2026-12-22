namespace Maldact.Client.Indexing;

/// <summary>Makes <see cref="GlobalConnectionStateIndexManager"/> available as a service.</summary>
public sealed class ConnectionStateIndexManager : IConnectionStateIndexManager
{
    /// <inheritdoc />
    public ConnectionStateIndex? GetCurrentState() => GlobalConnectionStateIndexManager.GetCurrentState();

    /// <inheritdoc />
    public void SetNewState(ConnectionStateIndex? state) => GlobalConnectionStateIndexManager.SetNewState(state);
}
