using System.Text;

namespace Maldact.Client.Networking;

/// <summary>The kinds of server responses.</summary>
public enum ResponseType
{
    /// <summary>The command succeeded.</summary>
    Ok,
    
    /// <summary>The command failed.</summary>
    Error,
    
    /// <summary>A stream was reserved and the server waits for the data connection.</summary>
    StreamReady,
    
    /// <summary>Not used.</summary>
    Result,
    
    /// <summary>A response that matches none of the other kinds.</summary>
    Status
}

/// <summary>A response from the server.</summary>
/// <param name="Type">Kind of the response.</param>
/// <param name="Message">First line of the response, including the status word.</param>
/// <param name="Payload">Additional output, or <see langword="null"/> if there is none.</param>
/// <param name="Port">Port to open the data connection on. Only set for <see cref="ResponseType.StreamReady"/>.</param>
/// <param name="ConnectionToken">
/// Token to open the data connection with. Only set for <see cref="ResponseType.StreamReady"/>.
/// </param>
public sealed record ServerResponse(
    ResponseType Type, 
    string Message,
    string? Payload,
    int? Port = null, 
    string? ConnectionToken = null)
{
    /// <summary>Parses a response.</summary>
    /// <param name="raw">The complete response text.</param>
    /// <exception cref="ArgumentException"><paramref name="raw"/> is empty.</exception>
    public static ServerResponse Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new ArgumentException("Cannot parse an empty server response.", nameof(raw));
        }

        using var reader = new StringReader(raw);
        
        var message = reader.ReadLine() ?? string.Empty;
        var parts = message.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        
        if (parts.Length == 0)
        {
            return new ServerResponse(ResponseType.Status, message, null);
        }

        var responseType = parts[0].TrimEnd(':');
        
        var payloadBuilder = new StringBuilder();
        bool isPayload = false;
        string? line;

        while ((line = reader.ReadLine()) != null)
        {
            var trimmed = line.Trim();
            
            if (isPayload && trimmed == "[PAYLOAD END]") break;
            
            if (isPayload) 
            {
                payloadBuilder.AppendLine(line);
            }
            
            if (!isPayload && trimmed == "[PAYLOAD START]") 
            {
                isPayload = true;
            }
        }

        var payload = payloadBuilder.Length > 0 ? payloadBuilder.ToString().TrimEnd() : null;
        
        return responseType switch
        {
            "OK" => new ServerResponse(ResponseType.Ok, message, payload),
            "ERROR" => new ServerResponse(ResponseType.Error, message, payload),
            "STREAM" when parts.Length >= 5 && int.TryParse(parts[2], out var port) 
                => new ServerResponse(ResponseType.StreamReady, message, payload, port, parts[4]),
            _ => new ServerResponse(ResponseType.Status, message, payload)
        };
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(Payload) 
            ? Message 
            : $"{Message}{Environment.NewLine}{Payload}";
    }
}