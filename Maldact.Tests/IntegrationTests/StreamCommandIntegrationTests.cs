using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using FluentAssertions;
using Maldact.Backend.Diagnostics;
using Maldact.Backend.Server;
using Maldact.Backend.Server.Authentication;
using Maldact.Backend.Server.Results;
using Maldact.Backend.Server.Streaming;
using Maldact.CLI.Common;
using Maldact.Client.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;

namespace Maldact.Tests.IntegrationTests;

/// <summary>Runs the <c>stream</c> command against a real server with a model that reports one event per stream.</summary>
[Collection("Integration")]
public sealed class StreamCommandIntegrationTests : IntegrationTestBase
{
    /// <summary>
    /// The server reads 64 values at a time. The tests send whole chunks, because the server can lose a shorter one at
    /// the end if the client closes the connection first.
    /// </summary>
    private const int ServerChunkBytes = 64 * sizeof(float);

    private readonly RecordingEngineFactory _engines = new();
    private readonly CancellationTokenSource _serverCts = new();
    private readonly Task _server;
    private readonly string[] _connection;
    private volatile ServerDiagnosticMetrics? _metrics;

    public StreamCommandIntegrationTests()
    {
        Out.Profile.Width = Error.Profile.Width = 300;

        // the listeners are started here, so that the server can be reached before the first test step
        var control = new TcpListener(IPAddress.Loopback, 0);
        var streaming = new TcpListener(IPAddress.Loopback, 0);
        control.Start();
        streaming.Start();
        var runtime = new ServerRuntime(control, streaming, CertificateManager.GetCertificate(),
            new Authenticator(new HashSet<AuthToken> { new("user") }, new HashSet<AuthToken>()),
            _engines, () => new InMemoryResultRepository());
        _server = Task.Run(() => runtime.RunAsync(
            _serverCts.Token, new SynchronousProgress<ServerDiagnosticMetrics>(metrics => _metrics = metrics)));
        _connection = ["--host", "127.0.0.1", "--port", $"{((IPEndPoint)control.LocalEndpoint).Port}", "--key", "user"];
    }

    [Theory]
    [InlineData("mistyped.bin", "Error: Could not find file")]
    [InlineData("", "Error")] // the directory itself, which can't be read
    public async Task Stream_FileCannotBeOpened_KeepsThePreviousResults(string fileName, string expectedError)
    {
        (await StreamFileAsync(new byte[2 * ServerChunkBytes])).Should().Be(0);
        await WaitForStreamToEndAsync();
        string before = await QueryResultsAsync();
        before.Should().Contain("RESULT Event");

        int exitCode = await App.RunAsync(["stream", "-f", Path.Combine(TestDirectory, fileName), .. _connection]);

        exitCode.Should().Be(1);
        Error.Output.Should().Contain(expectedError);
        (await QueryResultsAsync()).Should().Be(before);
        _engines.Streams.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(FloatStreamReader.BlockLength + 128, 0)]
    [InlineData(128, 1)]
    [InlineData(FloatStreamReader.BlockLength, 3)]
    public async Task Stream_File_SendsAllCompleteValuesAndWarnsAboutLeftoverBytes(int valueCount, int leftover)
    {
        float[] values = Enumerable.Range(0, valueCount).Select(i => i * 0.5f).ToArray();

        int exitCode = await StreamFileAsync([.. MemoryMarshal.AsBytes(values.AsSpan()), .. new byte[leftover]]);

        exitCode.Should().Be(0);
        await WaitForStreamToEndAsync();
        _engines.Streams.Single().SequenceEqual(values).Should().BeTrue();
        Error.Output.Should().Contain($"Total bytes ingested: {valueCount * sizeof(float)}");
        if (leftover > 0) Error.Output.Should().Contain($"Warning: The input ended with an incomplete 32-bit value. Leftover bytes that were not sent: {leftover}");
        else Error.Output.Should().NotContain("Warning");
        Out.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, "0 bytes read", "Diagnostic Hint")]
    [InlineData(1, "Input Error: The input has no complete 32-bit value", "Bytes read: 1")]
    [InlineData(3, "Input Error: The input has no complete 32-bit value", "Bytes read: 3")]
    public async Task Stream_NoCompleteValue_Fails(int byteCount, params string[] expectedMessages)
    {
        UseStandardInput(new MemoryStream(new byte[byteCount]));

        int exitCode = await App.RunAsync(["stream", .. _connection]);

        exitCode.Should().Be(1);
        Error.Output.Should().ContainAll(expectedMessages).And.Contain("from stdin...").And.NotContain("Total bytes");
    }

    [Fact]
    public async Task Stream_CancelledWhileWaitingForInput_ReturnsZero()
    {
        using var cts = new CancellationTokenSource();
        UseStandardInput(new WaitingStream(cts));

        int exitCode = await App.RunAsync(["stream", .. _connection], cts.Token);

        exitCode.Should().Be(0);
        Error.Output.Should().Contain("Streaming operation cancelled.");
    }

    private Task<int> StreamFileAsync(byte[] data)
    {
        string path = Path.Combine(TestDirectory, "input.bin");
        File.WriteAllBytes(path, data);
        return App.RunAsync(["stream", "-t", "0", "-f", path, .. _connection]);
    }

    private async Task WaitForStreamToEndAsync()
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            if (_metrics?.Sessions.Any(s => s.State == SlotState.Inactive) == true) return;
            await Task.Delay(100);
        }
        throw new TimeoutException("The server did not finish processing the stream.");
    }

    private async Task<string> QueryResultsAsync()
    {
        int start = Out.Output.Length;
        (await App.RunAsync(["results", "query", .. _connection])).Should().Be(0);
        return Out.Output[start..];
    }

    public override void Dispose()
    {
        _serverCts.Cancel();
        _server.Wait(TimeSpan.FromSeconds(10));
        base.Dispose();
    }

    /// <summary>Creates engines that record the values they receive and report an event for the first chunk.</summary>
    private sealed class RecordingEngineFactory : IInferenceEngineFactory
    {
        public List<List<float>> Streams { get; } = [];

        public IInferenceEngine Create(StreamTime sessionStartTime)
        {
            var values = new List<float>();
            Streams.Add(values);
            return new Engine(values, sessionStartTime);
        }

        private sealed class Engine(List<float> values, StreamTime start) : IInferenceEngine
        {
            public int InputDimension => 1;

            public Task<ResultEntry[]> ClassifyAsync(PipelineChunk chunk, CancellationToken ct = default)
            {
                bool isFirst = values.Count == 0;
                values.AddRange(chunk.CurrentData.ToArray());
                return Task.FromResult<ResultEntry[]>(isFirst
                    ? [new ResultEntry(new ClassificationClass("Event"), start, start, start, 1, Guid.NewGuid().ToString("N"))]
                    : []);
            }

            public void Dispose() { }
        }
    }

    /// <summary>Has no data, and cancels the command as soon as it waits for some.</summary>
    private sealed class WaitingStream(CancellationTokenSource cts) : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cts.CancelAfter(50);
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }
}
