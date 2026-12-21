using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using FluentAssertions;
using Maldact.Backend.ML.Packaging;
using Maldact.CLI.Commands.Server;
using Maldact.CLI.Common;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Server.Authentication;

namespace Maldact.Tests.IntegrationTests;

[Collection("Integration")]
public sealed class ServerRobustnessIntegrationTests : IntegrationTestBase
{
    private readonly ServerConfiguration _sampleServerConfig;
    private new readonly ModelSpecification _sampleModelSpec;

    public ServerRobustnessIntegrationTests()
    {
        _sampleServerConfig = new ServerConfiguration
        {
            ServerId = "test-node-01",
            AdminKeys = new() { "admin-token-xyz" },
            UserKeys = new() { "user-token-abc" }
        };

        _sampleModelSpec = new ModelSpecification
        {
            Name = "Integration_CNN_v1",
            Algorithm = ModelSpecification.AlgorithmType.Cnn,
            InputDimension = 2,
            OutputDimension = 1,
            WindowSize = 10,
            WindowStride = 2,
            Cnn = new CnnParameters { ChannelSizes = new[] { 16 }, KernelSize = 3, Stride = 1 }
        };
    }

    [Fact]
    public async Task Server_WhenSubjectedToMalformedCommandsAndDroppedSockets_SurvivesAndProcessesValidCommands()
    {
        string serverConfigPath = WriteConfigFile("serverConfig.json", _sampleServerConfig);
        await App.RunAsync(new[] { "config", "set", "server-configuration", serverConfigPath });

        ServerStartCommand.ArtifactOverride = new DeploymentArtifact
        {
            Specification = _sampleModelSpec,
            Contract = new PreprocessingContract(),
            Parameters = null!, 
            ConsolidatorConfiguration = null!
        };

        using var serverCts = new CancellationTokenSource();
        
        // boot the server in the background
        var serverTask = Task.Run(async () =>
        {
            await App.RunAsync(new[] { "server", "start", "5700", "5701", "mock.zip" }, serverCts.Token);
        });

        // wait until the server is listening
        bool isServerUp = false;
        for (int i = 0; i < 30; i++)
        {
            try
            {
                using var pingClient = new TcpClient();
                await pingClient.ConnectAsync("127.0.0.1", 5701);
                isServerUp = true;
                break; // The server is up and listening!
            }
            catch (SocketException)
            {
                await Task.Delay(500); // Sleep and try again
            }
        }

        if (!isServerUp)
        {
            throw new TimeoutException("The Maldact server failed to bind port 5601 within the CI timeout period.");
        }

        try
        {
            // Attack 1: Connect, complete TLS, send garbage data, and drop socket
            await ExecuteRawTcpAttackAsync(5700, "MALFORMED_GARBAGE_COMMAND: SELECT * FROM Users;");

            // Attack 2: Connect, complete TLS, send a valid command without authentication, and drop socket
            await ExecuteRawTcpAttackAsync(5700, "STREAM");

            // Attack 3: Abrupt TCP connection drop before TLS handshake even completes
            using (var rawClient = new TcpClient())
            {
                await rawClient.ConnectAsync("127.0.0.1", 5700);
                rawClient.Close(); 
            }
            
            var connectionState = new ConnectionStateIndex
            {
                Host = "127.0.0.1",
                Port = 5700,
                AuthToken = new AuthToken("admin-token-xyz")
            };
            
            // todo
            // ControlClient.ValidatorOverride = (sender, cert, chain, errors) => true;

            await using var maldactClient = await MaldactClient.ConnectAsync(connectionState);
            var response = await maldactClient.SendControlCommandAsync(new StatusServerCommand());

            // The server must still respond
            response.Should().NotBeNull();
            response.Payload.Should().Contain("activeStreamingSessions", "the server must return a valid JSON telemetry payload after surviving an attack");
        }
        finally
        {
            this.Error.Input.PushKey(ConsoleKey.Y);
            this.Error.Input.PushKey(ConsoleKey.Enter);
            
            await serverCts.CancelAsync();
            await serverTask;
            
            ServerStartCommand.ArtifactOverride = null;
            // ControlClient.ValidatorOverride = null;
            
            Terminal.Out = this.Out;
            Spectre.Console.AnsiConsole.Console = this.Out;
        }
    }

    private static async Task ExecuteRawTcpAttackAsync(int port, string payload)
    {
        using var client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", port);
        
        using var rawStream = client.GetStream();
        using var sslStream = new SslStream(rawStream, false, (sender, cert, chain, errors) => true, null);
        
        await sslStream.AuthenticateAsClientAsync("127.0.0.1");
        
        byte[] bytes = Encoding.UTF8.GetBytes(payload + Environment.NewLine);
        await sslStream.WriteAsync(bytes);
        
        // drop the connection without closing it properly, as in a crash
        client.Client.Close(0); 
    }
    
    [Fact]
    public async Task Server_WhenStreamingChannelSubjectedToAttacks_SurvivesAndProcessesValidCommands()
    {
        string serverConfigPath = WriteConfigFile("serverConfig.json", _sampleServerConfig);
        await App.RunAsync(new[] { "config", "set", "server-configuration", serverConfigPath });

        ServerStartCommand.ArtifactOverride = new DeploymentArtifact
        {
            Specification = _sampleModelSpec,
            Contract = new PreprocessingContract(),
            Parameters = null!, 
            ConsolidatorConfiguration = null!
        };

        using var serverCts = new CancellationTokenSource();
        
        var serverTask = Task.Run(async () =>
        {
            await App.RunAsync(new[] { "server", "start", "5600", "5601", "mock-artifact.zip" }, serverCts.Token);
        });

        bool isServerUp = false;
        for (int i = 0; i < 30; i++)
        {
            try
            {
                using var pingClient = new TcpClient();
                await pingClient.ConnectAsync("127.0.0.1", 5601);
                isServerUp = true;
                break; // The server is up and listening!
            }
            catch (SocketException)
            {
                await Task.Delay(500); // Sleep and try again
            }
        }

        if (!isServerUp)
        {
            throw new TimeoutException("The Maldact server failed to bind port 5601 within the CI timeout period.");
        }

        try
        {
            // Attack 1: Connect to the streaming port and immediately hang up (TCP FIN/RST)
            using (var rawClient = new TcpClient())
            {
                await rawClient.ConnectAsync("127.0.0.1", 5601);
                rawClient.Close(); 
            }

            // Attack 2: Connect, send random bytes, and drop the connection
            using (var rawClient = new TcpClient())
            {
                await rawClient.ConnectAsync("127.0.0.1", 5601);
                using var rawStream = rawClient.GetStream();
                
                // The TLS handshake fails, which the server must survive
                byte[] garbage = Encoding.UTF8.GetBytes("UNDEFINED_SLOT_ID: I AM A HACKER DROPPING MALFORMED DATA IN YOUR STREAM!!!");
                await rawStream.WriteAsync(garbage.AsMemory());
                
                rawClient.Client.Close(0);
            }

            await Task.Delay(100);

            // The control port must still respond
            var connectionState = new ConnectionStateIndex
            {
                Host = "127.0.0.1",
                Port = 5600,
                AuthToken = new AuthToken("admin-token-xyz")
            };
            
            // todo
            // ControlClient.ValidatorOverride = (sender, cert, chain, errors) => true;

            await using var maldactClient = await MaldactClient.ConnectAsync(connectionState, default);
            var response = await maldactClient.SendControlCommandAsync(new StatusServerCommand(), default);

            response.Should().NotBeNull();
            response.Payload.Should().Contain("activeStreamingSessions", "the server must survive streaming channel attacks and continue serving control payloads");
        }
        finally
        {
            // Press the keys that stop the server
            this.Error.Input.PushKey(ConsoleKey.Y);
            this.Error.Input.PushKey(ConsoleKey.Enter);

            await serverCts.CancelAsync();
            await serverTask;
            
            ServerStartCommand.ArtifactOverride = null;
            // ControlClient.ValidatorOverride = null;
        }
    }
}