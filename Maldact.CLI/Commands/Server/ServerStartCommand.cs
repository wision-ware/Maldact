using System.Net;
using System.Net.Sockets;
using Maldact.Backend.Diagnostics;
using Maldact.Backend.ML.Builders;
using Maldact.Backend.Server;
using Maldact.Backend.Server.Builders;
using Maldact.Backend.Server.Results;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Maldact.CLI.Rendering;
using Maldact.Client.Indexing;
using Maldact.Common.Configuration.JsonConfiguration;
using Maldact.Core.Config;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.CLI.Commands.Server;

using Spectre.Console.Cli;
using System.ComponentModel;

/// <summary>Arguments of <c>server start</c>.</summary>
public sealed class ServerStartSettings : GlobalCommandSettings
{
    /// <summary>Port for control connections.</summary>
    [CommandArgument(0, "[controlPort]")]
    [Description("Port to bind the server control to")]
    public int ControlPort { get; init; }
    
    /// <summary>Port for data connections.</summary>
    [CommandArgument(1, "[streamingPort]")]
    [Description("Port for data streaming")]
    public int StreamingPort { get; init; }

    /// <summary>The deployment artifact to serve.</summary>
    [CommandArgument(2, "[deploymentArtifactZip]")]
    [Description("Path to deployment artifact zip file")]
    public string ArtifactPath { get; init; } = string.Empty;
    
    /// <summary>Server configuration to use instead of the registered one.</summary>
    [CommandOption("--config <serverConfig>")]
    [Description("Path to server config file")]
    public string? ConfigPath { get; init; }
}

/// <summary>
/// The <c>server start</c> command: serves a deployment artifact and shows a live dashboard until stopped.
/// </summary>
/// <remarks>The server listens on the loopback interface only.</remarks>
public sealed class ServerStartCommand(
    ServerView view,
    IConfigurationIndexManager configurationIndexManager,
    IArtifactLoader artifactLoader) : AsyncCommand<ServerStartSettings>
{
    /// <inheritdoc />
    protected override async Task<int> ExecuteAsync(CommandContext context, ServerStartSettings settings, CancellationToken ct)
    {
        var runtime = await view.ShowStartingAsync(settings.ArtifactPath, progress => CreateRuntimeAsync(settings, progress));
        
        using var serverCancellation = new CancellationTokenSource();
        var currentMetrics = new ServerDiagnosticMetrics(DateTimeOffset.Now, 0, 0, 0, 0, Array.Empty<StreamDiagnostic>());
        var metricsProgress = new Progress<ServerDiagnosticMetrics>(m => currentMetrics = m);

        var runtimeTask = runtime.RunAsync(serverCancellation.Token, metricsProgress);
        await ThrowIfFailedAsync(runtimeTask, settings);

        ConsoleCancelEventHandler cancelHandler = (s, e) => e.Cancel = true;
        Console.CancelKeyPress += cancelHandler;

        try
        {
            while (true)
            {
                view.ShowRunning(settings.ControlPort);

                await view.ShowDashboardAsync(
                    () => currentMetrics,
                    shouldClose: () => ct.IsCancellationRequested || runtime.IsRemotelyKilled || runtimeTask.IsFaulted);
                await ThrowIfFailedAsync(runtimeTask, settings);

                if (await view.ConfirmShutdownAsync(runtime.IsRemotelyKilled)) break;
                await Task.Delay(800);
            }

            view.ShowStopping();
            await serverCancellation.CancelAsync();

            try
            {
                await runtimeTask;
            }
            catch (OperationCanceledException)
            {
            }

            view.ShowStopped();
            return 0;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    private async Task<ServerRuntime> CreateRuntimeAsync(ServerStartSettings settings, IProgress<ServerStartStep> progress)
    {
        progress.Report(ServerStartStep.LoadingConfiguration);
        var serverConfigProvider = ConfigurationLoader.Load<IConfigurationProvider<ServerConfiguration>>(() =>
            settings.ConfigPath is null
                ? configurationIndexManager.GetServerConfigurationProvider() 
                  ?? throw new InvalidDataException("No server configuration found in application index.")
                : new JsonConfigurationProvider<ServerConfiguration>(settings.ConfigPath));

        progress.Report(ServerStartStep.LoadingCertificate);
        var certificate = CertificateManager.GetCertificate();

        progress.Report(ServerStartStep.LoadingArtifact);
        var artifact = await artifactLoader.LoadAsync(settings.ArtifactPath);

        progress.Report(ServerStartStep.CreatingInferenceEngine);
        var inferenceFactory = new InferenceEngineFactory(artifact);
        var authenticator = serverConfigProvider.Config.BuildAuthenticator();

        progress.Report(ServerStartStep.BindingListeners);
        var runtime = new ServerRuntime(
            controlTcpListener: new TcpListener(IPAddress.Loopback, settings.ControlPort),
            streamingTcpListener: new TcpListener(IPAddress.Loopback, settings.StreamingPort),
            certificate: certificate,
            authenticator: authenticator,
            inferenceEngineFactory: inferenceFactory,
            resultRepositoryFactory: () => new InMemoryResultRepository()
        );
        
        await Task.Delay(200);
        return runtime;
    }

    /// <summary>Reports why the server stopped by itself, usually because a port is in use.</summary>
    private static async Task ThrowIfFailedAsync(Task runtimeTask, ServerStartSettings settings)
    {
        if (!runtimeTask.IsFaulted) return;

        try
        {
            await runtimeTask;
        }
        catch (SocketException ex)
        {
            throw new CliException(
                "Network Error", $"Could not listen on ports {settings.ControlPort} and {settings.StreamingPort}.", ex.Message);
        }
    }
}
