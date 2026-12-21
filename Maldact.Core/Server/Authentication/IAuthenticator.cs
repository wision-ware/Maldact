namespace Maldact.Core.Server.Authentication;

/// <summary>Checks access keys.</summary>
public interface IAuthenticator
{
    /// <summary>Looks up the access pass for a key.</summary>
    /// <param name="token">The key sent by the client.</param>
    /// <param name="pass">The pass for the key, or <see langword="null"/> if the key is unknown.</param>
    /// <returns><see langword="true"/> if the key is valid.</returns>
    bool Authenticate(AuthToken token, out AccessPass? pass);
}