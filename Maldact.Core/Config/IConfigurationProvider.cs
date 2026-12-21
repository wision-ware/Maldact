namespace Maldact.Core.Config;

/// <summary>Gives read and write access to a configuration object and its backing storage.</summary>
/// <typeparam name="TConfig">The configuration type.</typeparam>
public interface IConfigurationProvider<TConfig> : IReadonlyConfigurationProvider<TConfig> 
    where TConfig : class
{
    /// <summary>Replaces the in-memory configuration. Call <see cref="Flush"/> to persist it.</summary>
    /// <param name="config">The new configuration.</param>
    void Update(TConfig config);

    /// <summary>Writes the in-memory configuration to storage.</summary>
    void Flush();
}