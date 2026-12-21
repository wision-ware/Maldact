namespace Maldact.Client.Networking.ServerCommands;

/// <summary>Stops the server. Requires an admin key.</summary>
public sealed class StopServerCommand() : ServerCommand("stop");