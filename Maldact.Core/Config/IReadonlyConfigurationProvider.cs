namespace Maldact.Core.Config;

/// <summary>Gives read access to a configuration object.</summary>
/// <typeparam name="TConfig">The configuration type.</typeparam>
public interface IReadonlyConfigurationProvider<out TConfig> 
    where TConfig : class
{
    /// <summary>The current configuration.</summary>
    TConfig Config { get; }
}