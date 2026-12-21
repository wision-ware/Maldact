using System.Diagnostics;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace Maldact.Backend.Server.ControlProtocol.Responses;

/// <summary>The response to a command.</summary>
/// <param name="ResponseType">Outcome of the command.</param>
/// <param name="Message">Text for the first line of the response.</param>
/// <param name="Payload">Additional output, sent after the first line.</param>
public sealed record CommandResponse(CommandResponse.Type ResponseType, string Message, object? Payload = null)
{
    /// <summary>The outcome of a command.</summary>
    public enum Type
    {
        /// <summary>The command succeeded.</summary>
        Ok = 0,
        
        /// <summary>A stream was reserved. The message holds the port and token to connect with.</summary>
        Stream = 1,
        
        /// <summary>The command failed. The message holds the reason.</summary>
        Error = 2
    }
    
    /// <summary>
    /// Formats the response as sent to the client: a status line, followed by the payload between <c>[PAYLOAD
    /// START]</c> and <c>[PAYLOAD END]</c> if there is one.
    /// </summary>
    public override string ToString()
    {
        string identifier = ResponseType switch
        {
            Type.Ok => "OK",
            Type.Stream => "STREAM",
            Type.Error => "ERROR",
            _ => throw new InvalidOperationException($"Invalid response type mapping for: {ResponseType}")
        };

        var colon = string.IsNullOrWhiteSpace(Message) ? string.Empty : ": ";
        var nl = "\n";
        
        if (Payload is null)
        {
            return $"{identifier}{colon}{Message}{nl}";
        }

        return $"{identifier}{colon}{Message}{nl}[PAYLOAD START]{nl}{Payload}{nl}[PAYLOAD END]";
    }
}

/// <summary>Sends command responses to clients.</summary>
public static class CommandResponseExtensions 
{
    /// <summary>Sends a response.</summary>
    /// <param name="stream">The connection to the client.</param>
    /// <param name="response">The response to send.</param>
    /// <param name="cancellationToken">Cancels sending.</param>
    public static async Task WriteAsync(this SslStream stream, CommandResponse response, CancellationToken cancellationToken)
    {
        byte[] messageBytes = Encoding.UTF8.GetBytes(response.ToString());
        
        await stream.WriteAsync(messageBytes.AsMemory(), cancellationToken);
    }
}