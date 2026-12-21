using Maldact.Backend.Server.Authentication;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Server.Authentication;

namespace Maldact.Backend.Server.Builders;

/// <summary>Creates authenticators from the server configuration.</summary>
public static class AuthenticatorBuilderExtensions
{
    /// <summary>Creates an authenticator for the keys in the configuration.</summary>
    /// <param name="config">The server configuration.</param>
    /// <exception cref="InvalidOperationException">A key is listed as both a user key and an admin key.</exception>
    public static IAuthenticator BuildAuthenticator(this ServerConfiguration config)
    {
        if (config == null) throw new ArgumentNullException(nameof(config));

        // null if the JSON sets the property to null
        var users = config.UserKeys ?? Enumerable.Empty<string>();
        var admins = config.AdminKeys ?? Enumerable.Empty<string>();

        return new Authenticator(
            new HashSet<AuthToken>(users.Select(k => new AuthToken(k))), 
            new HashSet<AuthToken>(admins.Select(k => new AuthToken(k)))
        );
    }
}