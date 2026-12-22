using Maldact.CLI.Errors;

namespace Maldact.CLI.Common;

/// <summary>Loads configuration files and explains why one is invalid.</summary>
internal static class ConfigurationLoader
{
    /// <summary>Loads a configuration.</summary>
    /// <param name="load">Loads and validates the file.</param>
    /// <returns>The result of <paramref name="load"/>.</returns>
    /// <exception cref="CliException">The configuration is malformed or fails validation.</exception>
    public static T Load<T>(Func<T> load)
    {
        try
        {
            return load();
        }
        catch (InvalidOperationException ex)
        {
            throw new CliException("Configuration Error", ex.Message);
        }
    }
}
