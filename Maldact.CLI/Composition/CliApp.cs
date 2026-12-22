using Maldact.CLI.Commands.Config;
using Maldact.CLI.Commands.Config.Get;
using Maldact.CLI.Commands.Config.Set;
using Maldact.CLI.Commands.Connect;
using Maldact.CLI.Commands.Dataset;
using Maldact.CLI.Commands.Disconnect;
using Maldact.CLI.Commands.Model;
using Maldact.CLI.Commands.Results;
using Maldact.CLI.Commands.Server;
using Maldact.CLI.Commands.Status;
using Maldact.CLI.Commands.Stream;
using Maldact.CLI.Errors;
using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace Maldact.CLI.Composition;

/// <summary>Defines the commands of the <c>maldact</c> tool.</summary>
public static class CliApp
{
    /// <summary>Creates the application with all commands.</summary>
    /// <param name="services">
    /// The services that commands can use. Services added later are available to the commands run after that.
    /// </param>
    public static CommandApp Create(IServiceCollection services)
    {
        var app = new CommandApp(new TypeRegistrar(services));

        app.Configure(config =>
        {
            config.SetApplicationName("maldact");

            config.SetExceptionHandler((exception, _) => HandleException(services, exception));

            config.AddBranch("server", server =>
            {
                server.AddCommand<ServerStartCommand>("start");
                server.AddCommand<ServerStopCommand>("stop");
                server.AddCommand<ServerStatusCommand>("status");
            });

            config.AddBranch("model", model =>
            {
                model.AddCommand<ModelTrainCommand>("train");
            });

            config.AddBranch("results", results =>
            {
                results.AddCommand<ResultsLatestCommand>("latest");
                results.AddCommand<ResultsGetCommand>("get");
                results.AddCommand<ResultsDeleteCommand>("delete");
                results.AddCommand<ResultsQueryCommand>("query");
                results.AddBranch("query", query =>
                {
                    query.AddCommand<ResultsQueryDeleteCommand>("delete");
                });
            });

            config.AddCommand<ConnectCommand>("connect");
            config.AddCommand<DisconnectCommand>("disconnect");
            config.AddCommand<StatusCommand>("status");
            config.AddCommand<StreamCommand>("stream");

            config.AddBranch("config", cfg =>
            {
                cfg.AddBranch("get", get =>
                {
                    get.AddCommand<ConfigGetModelSpecificationCommand>("model-specification");
                    get.AddCommand<ConfigGetPreprocessingContractCommand>("preprocessing-contract");
                    get.AddCommand<ConfigGetTrainingConfigurationCommand>("training-configuration");
                    get.AddCommand<ConfigGetServerConfigurationCommand>("server-configuration");
                });
                cfg.AddBranch("set", set =>
                {
                    set.AddCommand<ConfigSetModelSpecificationCommand>("model-specification");
                    set.AddCommand<ConfigSetPreprocessingContractCommand>("preprocessing-contract");
                    set.AddCommand<ConfigSetTrainingConfigurationCommand>("training-configuration");
                    set.AddCommand<ConfigSetServerConfigurationCommand>("server-configuration");
                });
                cfg.AddCommand<ConfigListCommand>("list");
            });

            config.AddBranch("dataset", dataset =>
            {
                dataset.AddCommand<DatasetProcessCommand>("process");
            });
        });

        return app;
    }

    /// <summary>Shows an exception. Uses its own provider, because there is no resolver for command-line parse errors.</summary>
    private static int HandleException(IServiceCollection services, Exception exception)
    {
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ErrorHandler>().Handle(exception);
    }
}
