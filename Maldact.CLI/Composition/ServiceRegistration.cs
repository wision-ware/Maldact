using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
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
        services.AddSingleton<IConfigurationInspector, ConfigurationInspector>();
        services.AddSingleton<IConnectionStateIndexManager, ConnectionStateIndexManager>();
        services.AddSingleton<IConnectionResolver, ConnectionResolver>();
        services.AddSingleton<IServerConnector, ServerConnector>();
        services.AddSingleton<IArtifactLoader, ArtifactLoader>();
        services.AddSingleton<IStreamInputSource, StreamInputSource>();
        services.AddSingleton<ErrorHandler>();

        services.AddSingleton<ConfigView>();
        services.AddSingleton<ConnectionView>();
        services.AddSingleton<DatasetView>();
        services.AddSingleton<ResultsView>();
        services.AddSingleton<ServerView>();
        services.AddSingleton<StatusView>();
        services.AddSingleton<StreamView>();
        services.AddSingleton<TrainingView>();
        return services;
    }
}
