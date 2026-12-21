using System.Text.Json;
using System.Text.Json.Serialization;

namespace Maldact.Backend.Diagnostics;

/// <summary>Converts <see cref="ServerDiagnosticMetrics"/> to and from JSON.</summary>
public static class DiagnosticMetricsSerializer
{
    /// <summary>Serializes metrics to UTF-8 JSON.</summary>
    public static byte[] SerializeToUtf8Bytes(ServerDiagnosticMetrics metrics)
    {
        return JsonSerializer.SerializeToUtf8Bytes(metrics, DiagnosticJsonContext.Default.ServerDiagnosticMetrics);
    }
    
    /// <summary>Reads metrics from UTF-8 JSON.</summary>
    /// <exception cref="InvalidDataException">The JSON is the literal <see langword="null"/>.</exception>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    public static ServerDiagnosticMetrics DeserializeFromUtf8Bytes(ReadOnlySpan<byte> utf8Bytes)
    {
        return JsonSerializer.Deserialize(utf8Bytes, DiagnosticJsonContext.Default.ServerDiagnosticMetrics)
               ?? throw new InvalidDataException("Failed to deserialize diagnostic metrics from the server payload.");
    }
    
    /// <summary>Serializes metrics to a JSON string.</summary>
    public static string SerializeToString(ServerDiagnosticMetrics metrics)
    {
        return JsonSerializer.Serialize(metrics, DiagnosticJsonContext.Default.ServerDiagnosticMetrics);
    }
    
    /// <summary>Reads metrics from a JSON string.</summary>
    /// <exception cref="InvalidDataException">The JSON is the literal <see langword="null"/>.</exception>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    public static ServerDiagnosticMetrics DeserializeFromString(string jsonString)
    {
        return JsonSerializer.Deserialize(jsonString, DiagnosticJsonContext.Default.ServerDiagnosticMetrics)
               ?? throw new InvalidDataException("Failed to deserialize diagnostic metrics from the provided JSON string.");
    }
}

/// <summary>Source-generated JSON metadata for <see cref="ServerDiagnosticMetrics"/>.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ServerDiagnosticMetrics))]
internal partial class DiagnosticJsonContext : JsonSerializerContext
{
    // implemented by the JSON source generator
}