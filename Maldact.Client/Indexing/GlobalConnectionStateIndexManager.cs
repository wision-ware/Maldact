using System.Text.Json;
using Maldact.Client.Networking;

namespace Maldact.Client.Indexing;

/// <summary>
/// Stores the current server connection in <c>connection.json</c>. The access key is saved in plain text.
/// </summary>
public static class GlobalConnectionStateIndexManager
{
    private static readonly JsonSerializerOptions Options = new() 
    { 
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
    
    private static string StateFilePath => Path.Combine(IndexingInvariantManager.GetConfigDirectory(), "connection.json");

    /// <summary>Loads the saved connection.</summary>
    /// <returns>The connection, or <see langword="null"/> if there is none or the file is malformed.</returns>
    public static ConnectionStateIndex? GetCurrentState()
    {
        if (!File.Exists(StateFilePath)) return null;

        try
        {
            using var stream = new FileStream(StateFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return JsonSerializer.Deserialize<ConnectionStateIndex>(stream, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Replaces the saved connection.</summary>
    /// <param name="state">The new connection, or <see langword="null"/> to delete it.</param>
    public static void SetNewState(ConnectionStateIndex? state)
    {
        if (state == null)
        {
            Clear();
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(StateFilePath)!);

        using var stream = new FileStream(StateFilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        JsonSerializer.Serialize(stream, state, Options);
    }

    /// <summary>Deletes the saved connection.</summary>
    public static void Clear()
    {
        if (File.Exists(StateFilePath)) File.Delete(StateFilePath);
    }
}