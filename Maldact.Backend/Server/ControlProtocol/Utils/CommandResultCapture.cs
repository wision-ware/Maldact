using System.Text;
using Maldact.Backend.Server.ControlProtocol.Responses;

namespace Maldact.Backend.Server.ControlProtocol.Utils;

/// <summary>Collects what a command prints and turns it into a response.</summary>
public sealed class CommandResultCapture : TextWriter
{
    /// <summary>The type that the response will have.</summary>
    public CommandResponse.Type ResultType { get; set; } = CommandResponse.Type.Ok;

    private readonly StringBuilder _sb = new();
    
    /// <inheritdoc />
    public override void Write(char value) => _sb.Append(value);

    /// <inheritdoc />
    public override void Write(string? value) => _sb.Append(value);

    /// <summary>Creates a response with the first printed line as its message and the rest as its payload.</summary>
    /// <exception cref="InvalidOperationException">Nothing was printed.</exception>
    public CommandResponse GetCommandResponse()
    {
        if (_sb.Length == 0)
        {
            throw new InvalidOperationException("No output to parse from the command execution buffer.");
        }

        using var reader = new StringReader(_sb.ToString());
        
        var message = reader.ReadLine() ?? string.Empty;
        
        var payload = reader.ReadToEnd();
        
        return new CommandResponse(
            ResultType, 
            message, 
            string.IsNullOrWhiteSpace(payload) ? null : payload.TrimEnd());
    }

    /// <summary>Discards everything printed so far.</summary>
    public void Clear() => _sb.Clear();

    /// <inheritdoc />
    public override Encoding Encoding => Encoding.UTF8;
}