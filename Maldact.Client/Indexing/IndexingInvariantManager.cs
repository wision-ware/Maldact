namespace Maldact.Client.Indexing;

/// <summary>Locates the directory for Maldact's per-user files.</summary>
public static class IndexingInvariantManager
{
    private static string? _overrideDirectory = null;

    /// <summary>
    /// Gets the directory: <c>Maldact</c> in the application data folder on Windows, <c>~/.maldact</c> elsewhere. It
    /// may not exist yet.
    /// </summary>
    public static string GetConfigDirectory()
    {
        if (!string.IsNullOrEmpty(_overrideDirectory))
        {
            return _overrideDirectory;
        }

        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Maldact");
        }
        
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".maldact");
    }
    
    /// <summary>Redirects the directory, so that tests don't touch the user's files.</summary>
    /// <param name="path">The directory to use, or <see langword="null"/> to restore the default.</param>
    internal static void OverrideSandboxPath(string? path)
    {
        _overrideDirectory = path; 
    }
}