using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.Authentication;

/// <summary>Checks access keys against a fixed set held in memory.</summary>
public class Authenticator : IAuthenticator
{
    private readonly Dictionary<AuthToken, AccessPass> _passes;
    
    /// <summary>Creates an authenticator.</summary>
    /// <param name="userTokens">Keys with user access.</param>
    /// <param name="adminTokens">Keys with admin access.</param>
    /// <exception cref="InvalidOperationException">A key is in both sets.</exception>
    public Authenticator(IReadOnlySet<AuthToken> userTokens, IReadOnlySet<AuthToken> adminTokens)
    {
        ArgumentNullException.ThrowIfNull(userTokens);
        ArgumentNullException.ThrowIfNull(adminTokens);

        int capacity = userTokens.Count + adminTokens.Count;
        _passes = new Dictionary<AuthToken, AccessPass>(capacity);

        foreach (var token in userTokens)
        {
            _passes.Add(token, new AccessPass(AccessPass.Role.User));
        }

        foreach (var token in adminTokens)
        {
            if (!_passes.TryAdd(token, new AccessPass(AccessPass.Role.Admin)))
            {
                throw new InvalidOperationException(
                    $"Security Configuration Error: Token '{token}' is ambiguously mapped to multiple roles.");
            }
        }
    }

    /// <inheritdoc />
    public bool Authenticate(AuthToken token, out AccessPass? pass)
    {
        return _passes.TryGetValue(token, out pass);
    }
}