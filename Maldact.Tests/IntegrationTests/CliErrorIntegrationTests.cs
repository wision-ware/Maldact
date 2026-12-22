using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Maldact.Backend.ML.Packaging;
using Maldact.Backend.Server;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Tests.IntegrationTests;

/// <summary>Checks that failed commands print a short message to standard error and return 1.</summary>
[Collection("Integration")]
public sealed class CliErrorIntegrationTests : IntegrationTestBase
{
    [Theory]
    [InlineData("Unknown command 'nosuch'", "nosuch")]
    [InlineData("Unexpected option 'version'", "--version")]
    [InlineData("Failed to convert 'abc' to Int32", "server", "start", "abc")]
    public async Task InvalidCommandLine_PrintsShortMessage(string expected, params string[] args)
    {
        int exitCode = await App.RunAsync(args);

        exitCode.Should().Be(1);
        Error.Output.Should().Contain($"Error: {expected}").And.NotContain("   at ");
    }

    [Theory]
    [InlineData("connect")]
    [InlineData("stream")]
    [InlineData("server status")]
    [InlineData("server stop")]
    [InlineData("results latest")]
    public async Task UnreachableServer_PrintsNetworkError(string command)
    {
        int port = GetFreePort();

        int exitCode = await App.RunAsync(WithConnection(command, port));

        exitCode.Should().Be(1);
        Error.Output.Should().Contain($"Network Error: Could not reach the server at 127.0.0.1:{port}.");
    }

    [Theory]
    [InlineData("connect")]
    [InlineData("stream")]
    [InlineData("server status")]
    [InlineData("server stop")]
    [InlineData("results latest")]
    public async Task RejectedKey_PrintsAuthenticationError(string command)
    {
        int exitCode = await RunWithFakeServerAsync(command, "ERROR: Unauthorized");

        exitCode.Should().Be(1);
        Error.Output.Should().Contain("Authentication Failed: The server rejected the provided token.");
    }

    [Theory]
    [InlineData("server stop", "Error: ERROR: Not [allowed]")]
    [InlineData("results latest", "Server Error: ERROR: Not [allowed]")]
    [InlineData("stream", "Server Error: Failed to establish stream routing.")]
    public async Task CommandRefusedByServer_PrintsItsMessage(string command, string expected)
    {
        int exitCode = await RunWithFakeServerAsync(command, "OK", "ERROR: Not [allowed]");

        exitCode.Should().Be(1);
        Error.Output.Should().Contain(expected);
        Out.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task ModelTrain_InvalidConfiguration_ShowsWhichValuesAreInvalid()
    {
        string trainingPath = Path.Combine(TestDirectory, "bad.json");
        await File.WriteAllTextAsync(trainingPath, """{ "maxEpochs": -5, "batchSize": 16 }""");
        string modelPath = WriteConfigFile("model.json", _sampleModelSpec);

        int exitCode = await App.RunAsync(
            ["model", "train", TestDirectory, "out.zip", "--train-config", trainingPath, "--model-spec", modelPath]);

        exitCode.Should().Be(1);
        Error.Output.Should().Contain("Configuration Error: Configuration validation failed for")
            .And.Contain("- The field MaxEpochs must be between").And.NotContain("BatchSize");
    }

    [Theory]
    [InlineData("- The InputDimension field is required.", "dataset", "process", "data", "--contract")]
    [InlineData("- ServerId is required", "server", "start", "0", "0", "mock.zip", "--config")]
    public async Task InvalidConfigurationFile_ShowsWhichValuesAreInvalid(string expected, params string[] args)
    {
        string path = Path.Combine(TestDirectory, "bad.json");
        await File.WriteAllTextAsync(path, "{}");

        int exitCode = await App.RunAsync([.. args, path]);

        exitCode.Should().Be(1);
        Error.Output.Should().Contain("Configuration Error: Configuration validation failed for")
            .And.Contain(expected).And.NotContain("InvalidOperationException");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ServerStart_PortInUse_FailsInsteadOfShowingTheDashboard(bool controlPortInUse)
    {
        // arrange
        using var occupant = new TcpListener(IPAddress.Loopback, 0);
        occupant.Start();
        int usedPort = ((IPEndPoint)occupant.LocalEndpoint).Port;
        int freePort = GetFreePort();
        UseArtifact(new DeploymentArtifact
        {
            Specification = _sampleModelSpec, Contract = new PreprocessingContract(), Parameters = null!, ConsolidatorConfiguration = null!
        });
        string configPath = WriteConfigFile("server.json", new ServerConfiguration
        {
            ServerId = "s", AdminKeys = ["admin"], UserKeys = ["user"]
        });
        int controlPort = controlPortInUse ? usedPort : freePort;
        int streamingPort = controlPortInUse ? freePort : usedPort;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)); // closes the dashboard if it is shown

        // act
        int exitCode = await App.RunAsync(
            ["server", "start", $"{controlPort}", $"{streamingPort}", "mock.zip", "--config", configPath], timeout.Token);

        // assert
        exitCode.Should().Be(1);
        Error.Output.Should().Contain($"Network Error: Could not listen on ports {controlPort} and {streamingPort}.");
        Out.Output.Should().NotContain("Server running");

        // the other port must be free again
        using var probe = new TcpListener(IPAddress.Loopback, freePort);
        probe.Invoking(p => p.Start()).Should().NotThrow();
    }

    /// <summary>Runs a command against a server that sends one of the responses for each line it receives.</summary>
    private async Task<int> RunWithFakeServerAsync(string command, params string[] responses)
    {
        using var certificate = CertificateManager.GetCertificate();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = new SslStream(client.GetStream());
            await stream.AuthenticateAsServerAsync(certificate);
            using var reader = new StreamReader(stream);
            foreach (string response in responses)
            {
                await reader.ReadLineAsync();
                await stream.WriteAsync(Encoding.UTF8.GetBytes(response + "\n"));
            }
        });

        int exitCode = await App.RunAsync(WithConnection(command, ((IPEndPoint)listener.LocalEndpoint).Port));
        await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
        return exitCode;
    }

    private static string[] WithConnection(string command, int port) => command == "connect"
        ? ["connect", "127.0.0.1", $"{port}", "key"]
        : [.. command.Split(' '), "--host", "127.0.0.1", "--port", $"{port}", "--key", "key"];

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
