namespace Maldact.Client.Indexing;

/// <summary>Stores the current server connection.</summary>
public interface IConnectionStateIndexManager
{
    /// <inheritdoc cref="GlobalConnectionStateIndexManager.GetCurrentState"/>
    ConnectionStateIndex? GetCurrentState();

    /// <inheritdoc cref="GlobalConnectionStateIndexManager.SetNewState"/>
    void SetNewState(ConnectionStateIndex? state);
}
