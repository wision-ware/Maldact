namespace Maldact.Client.Indexing;

/// <summary>The kinds of configuration files that can be registered.</summary>
public enum ConfigurationKind { Server, Preprocessing, Training, Model }

/// <summary>The state of a registered configuration file.</summary>
public enum ConfigurationFileState
{
    /// <summary>No file is registered.</summary>
    Unset,

    /// <summary>The registered file doesn't exist.</summary>
    NotFound,

    /// <summary>The file is malformed or fails validation.</summary>
    Invalid,

    /// <summary>The file contains a valid configuration.</summary>
    Valid
}

/// <summary>The result of checking a registered configuration file.</summary>
/// <param name="Kind">Kind of the configuration.</param>
/// <param name="Path">The registered path, or <see langword="null"/> if there is none.</param>
/// <param name="State">State of the file.</param>
public sealed record ConfigurationFileReport(ConfigurationKind Kind, string? Path, ConfigurationFileState State);
