using System.Text;

namespace Maldact.Client.Networking.ServerCommands;

/// <summary>A command of the control protocol.</summary>
public class ServerCommand
{
    private readonly string _commandText;

    /// <summary>Creates a command.</summary>
    /// <param name="commandText">The command line to send, without the line break.</param>
    public ServerCommand(string commandText)
    {
        _commandText = commandText;
    }

    /// <summary>Encodes the command for sending, including the line break.</summary>
    public byte[] GetBytes() => Encoding.UTF8.GetBytes($"{_commandText}\n");
}