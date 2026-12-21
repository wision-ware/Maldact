using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.Streaming;

/// <summary>The states of a streaming slot.</summary>
public enum SlotState
{
    /// <summary>Waiting for the client's data connection.</summary>
    Reserved = 0,
    
    /// <summary>Receiving data.</summary>
    Active = 1,
    
    /// <summary>
    /// The stream has ended. The results stay available until the same access key starts a new stream.
    /// </summary>
    Inactive = 2
}

/// <summary>A stream of one access key and its results.</summary>
internal class StreamingSlot
{
    private int _state;

    /// <summary>The results of the stream.</summary>
    public IResultRepository Repository { get; }
    
    /// <summary>The current state.</summary>
    public SlotState State => (SlotState)_state;

    /// <summary>IP address of the client, or <see langword="null"/> before it connects.</summary>
    public string? RemoteEndpoint { get; private set; }

    /// <summary>When the client connected, in UTC.</summary>
    public DateTimeOffset? ConnectedAt { get; private set; }

    /// <summary>When the client disconnected, in UTC.</summary>
    public DateTimeOffset? DisconnectedAt { get; private set; }

    /// <summary>Creates a reserved slot.</summary>
    /// <param name="repository">Stores the results of the stream.</param>
    public StreamingSlot(IResultRepository repository)
    {
        Repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _state = (int)SlotState.Reserved;
    }

    /// <summary>Marks the slot as active if it is still reserved.</summary>
    /// <param name="endpoint">IP address of the client.</param>
    /// <returns>Whether the slot was reserved.</returns>
    public bool TryActivate(string endpoint)
    {
        if (Interlocked.CompareExchange(ref _state, (int)SlotState.Active, (int)SlotState.Reserved) != (int)SlotState.Reserved)
        {
            return false;
        }

        RemoteEndpoint = endpoint;
        ConnectedAt = DateTimeOffset.UtcNow;
        
        return true;
    }

    /// <summary>Marks an active slot as inactive.</summary>
    public void Deactivate()
    {
        if (Interlocked.CompareExchange(ref _state, (int)SlotState.Inactive, (int)SlotState.Active) == (int)SlotState.Active)
        {
            DisconnectedAt = DateTimeOffset.UtcNow;
        }
    }
}