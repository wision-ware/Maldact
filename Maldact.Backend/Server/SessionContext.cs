using Maldact.Backend.Diagnostics;
using Maldact.Backend.Server.Streaming;
using Maldact.Core.ML;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Maldact.Core.Server;
using Maldact.Core.Server.Authentication;
using Maldact.Core.Streaming;

namespace Maldact.Backend.Server;

/// <summary>The state of a control connection and the server functions available to its commands.</summary>
internal class SessionContext
{
    /// <summary>Finds the streaming slot of an access pass.</summary>
    /// <param name="accessPass">The pass to look up.</param>
    /// <param name="slot">The slot, or <see langword="null"/> if the pass has none.</param>
    /// <returns>Whether the pass has a slot.</returns>
    public delegate bool SlotTryGetter(AccessPass accessPass, out StreamingSlot? slot);
    
    /// <summary>Reserves a new streaming slot for an access pass, replacing its previous slot and results.</summary>
    /// <param name="accessPass">The pass to reserve for.</param>
    /// <param name="slot">The new slot, or <see langword="null"/> if none was reserved.</param>
    /// <returns><see langword="false"/> if the pass already has a reserved or active slot.</returns>
    public delegate bool SlotTryBooker(AccessPass accessPass, out StreamingSlot? slot);

    private readonly CancellationTokenSource _runtimeCancellationTokenSource;

    /// <summary>Creates an unauthenticated session.</summary>
    /// <param name="authenticator">Checks access keys.</param>
    /// <param name="streamingManager">Accepts the session's data connections.</param>
    /// <param name="slotGetter">Finds existing slots.</param>
    /// <param name="slotBooker">Reserves new slots.</param>
    /// <param name="diagnosticsGetter">
    /// Returns the latest metrics, or <see langword="null"/> if there are none yet.
    /// </param>
    /// <param name="runtimeCancellationTokenSource">Stops the server when cancelled.</param>
    public SessionContext(
        IAuthenticator authenticator, 
        StreamingManager streamingManager,
        SlotTryGetter slotGetter,
        SlotTryBooker slotBooker,
        Func<ServerDiagnosticMetrics?> diagnosticsGetter,
        CancellationTokenSource runtimeCancellationTokenSource)
    {
        Authenticator = authenticator ?? throw new ArgumentNullException(nameof(authenticator));
        StreamingManager = streamingManager ?? throw new ArgumentNullException(nameof(streamingManager));
        TryGetSlot = slotGetter ?? throw new ArgumentNullException(nameof(slotGetter));
        TryBookSlot = slotBooker ?? throw new ArgumentNullException(nameof(slotBooker));
        GetServerDiagnosticMetrics = diagnosticsGetter ?? throw new ArgumentNullException(nameof(diagnosticsGetter));
        _runtimeCancellationTokenSource = runtimeCancellationTokenSource ?? throw new ArgumentNullException(nameof(runtimeCancellationTokenSource));
        
        Id = new SessionId();
    }
    
    /// <summary>Checks access keys.</summary>
    public IAuthenticator Authenticator { get; }
    
    /// <summary>Accepts data connections.</summary>
    public StreamingManager StreamingManager { get; }

    /// <summary>Unique ID of the session.</summary>
    public SessionId Id { get; }

    /// <summary>The session's access pass, or <see langword="null"/> before authentication.</summary>
    public AccessPass? AccessPass { get; private set; }
    
    /// <summary>Whether the session has authenticated.</summary>
    public bool IsAuthenticated => AccessPass is not null;

    /// <summary>Finds the streaming slot of an access pass.</summary>
    public SlotTryGetter TryGetSlot { get; }

    /// <summary>Reserves a new streaming slot for an access pass.</summary>
    public SlotTryBooker TryBookSlot { get; }
    
    /// <summary>Returns the server's latest metrics.</summary>
    public Func<ServerDiagnosticMetrics?> GetServerDiagnosticMetrics { get; }
    
    /// <summary>Cancelled when the server shuts down.</summary>
    public CancellationToken ServerCancellationToken => _runtimeCancellationTokenSource.Token;

    /// <summary>Marks the session as authenticated.</summary>
    /// <param name="pass">The pass that belongs to the client's access key.</param>
    /// <exception cref="InvalidOperationException">The session is already authenticated.</exception>
    public void SetAuthenticatedState(AccessPass pass)
    {
        if (IsAuthenticated) throw new InvalidOperationException("Session is already authenticated.");
        AccessPass = pass ?? throw new ArgumentNullException(nameof(pass));
    }

    /// <summary>Stops the server after half a second.</summary>
    /// <exception cref="UnauthorizedAccessException">The session has no admin access.</exception>
    public void RequestServerShutdown()
    {
        if (AccessPass?.AccessRole != AccessPass.Role.Admin)
            throw new UnauthorizedAccessException("Only administrators can initiate a server shutdown.");
        
        // wait until the response has been sent
        _ = Task.Run(async () => 
        {
            await Task.Delay(500);
            _runtimeCancellationTokenSource.Cancel();
        });
    }
}