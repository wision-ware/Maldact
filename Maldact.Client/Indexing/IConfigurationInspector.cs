namespace Maldact.Client.Indexing;

/// <summary>Checks the registered configuration files.</summary>
public interface IConfigurationInspector
{
    /// <summary>Checks every kind of configuration file.</summary>
    /// <returns>One report for each kind, or <see langword="null"/> if there is no configuration index.</returns>
    IReadOnlyList<ConfigurationFileReport>? Inspect();
}
