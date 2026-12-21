using Maldact.Core.Server.Authentication;

namespace Maldact.Client.Networking.ServerCommands;

/// <summary>Logs the session in.</summary>
/// <param name="authToken">The access key.</param>
public sealed class AuthenticateServerCommand(AuthToken authToken) 
    : ServerCommand($"authenticate {authToken.Value}");
