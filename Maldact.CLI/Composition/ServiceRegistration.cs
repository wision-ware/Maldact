using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Microsoft.Extensions.DependencyInjection;

namespace Maldact.CLI.Composition;

/// <summary>Registers the services that commands use.</summary>
public static class ServiceRegistration
{
    /// <summary>Adds the services of the <c>maldact</c> tool.</summary>
    /// <param name="services">The collection to add to.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddMaldactCli(this IServiceCollection services)
    {
        services.AddSingleton<ITerminal, Terminal>();
        services.AddSingleton<IConfigurationIndexManager, ConfigurationIndexManager>();
        services.AddSingleton<IConnectionStateIndexManager, ConnectionStateIndexManager>();
        services.AddSingleton<IConnectionResolver, ConnectionResolver>();
        services.AddSingleton<IArtifactLoader, ArtifactLoader>();
        services.AddSingleton<IStreamInputSource, StreamInputSource>();
        return services;
    }
}
