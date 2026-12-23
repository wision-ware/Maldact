using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using FluentAssertions;
using Maldact.Backend.Server;
using Maldact.Backend.Server.Authentication;
using Maldact.Backend.Server.Results;
using Maldact.Client.Streaming;
using Maldact.Core.Data;
using Maldact.Core.ML;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;

namespace Maldact.Tests.IntegrationTests;

/// <summary>Runs the <c>stream</c> command against a real server with a model that reports one event per chunk.</summary>
[Collection("Integration")]
public sealed class StreamCommandIntegrationTests : IntegrationTestBase
{
    /// <summary>The server processes 64 values at a time.</summary>
    private const int ServerChunkBytes = 64 * sizeof(float);

    private readonly RecordingEngineFactory _engines = new();
    private readonly CancellationTokenSource _serverCts = new();
    private readonly Task _server;
    private readonly string[] _connection;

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
        _server = Task.Run(() => runtime.RunAsync(_serverCts.Token));
        _connection = ["--host", "127.0.0.1", "--port", $"{((IPEndPoint)control.LocalEndpoint).Port}", "--key", "user"];
    }

    [Theory]
    [InlineData("mistyped.bin", "Error: Could not find file")]
    [InlineData("", "Error")] // the directory itself, which can't be read
    public async Task Stream_FileCannotBeOpened_KeepsThePreviousResults(string fileName, string expectedError)
    {
        (await StreamFileAsync(new byte[2 * ServerChunkBytes])).Should().Be(0);
        string before = await QueryResultsAsync();
        before.Should().Contain("RESULT Event");

        int exitCode = await App.RunAsync(["stream", "-f", Path.Combine(TestDirectory, fileName), .. _connection]);

        exitCode.Should().Be(1);
        Error.Output.Should().Contain(expectedError);
        (await QueryResultsAsync()).Should().Be(before);
        _engines.Streams.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(FloatStreamReader.BlockLength + 100, 0)]
    [InlineData(100, 1)]
    [InlineData(FloatStreamReader.BlockLength, 3)]
    public async Task Stream_File_SendsAllCompleteValuesAndWarnsAboutLeftoverBytes(int valueCount, int leftover)
    {
        float[] values = Enumerable.Range(0, valueCount).Select(i => i * 0.5f).ToArray();

        int exitCode = await StreamFileAsync([.. MemoryMarshal.AsBytes(values.AsSpan()), .. new byte[leftover]]);

        exitCode.Should().Be(0);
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

    [Fact]
    public async Task Stream_SlowModel_ReturnsAfterAllResultsAreSaved()
    {
        // takes over a second, and the last chunk is shorter than the others
        const int chunks = 100;
        _engines.BeforeChunk = (_, ct) => Task.Delay(10, ct);

        (await StreamFileAsync(new byte[chunks * ServerChunkBytes + 40])).Should().Be(0);

        CountEvents(await QueryResultsAsync()).Should().Be(chunks + 1);
        _engines.Streams.Single().Should().HaveCount(chunks * 64 + 10);
        Error.Output.Should().Contain("The server has processed all data.");
    }

    [Fact]
    public async Task Stream_WhileTheServerIsProcessing_ResultsCanBeQueried()
    {
        var gate = new TaskCompletionSource();
        _engines.BeforeChunk = (chunk, _) => chunk == 0 ? Task.CompletedTask : gate.Task;
        var streaming = StreamFileAsync(new byte[3 * ServerChunkBytes]);
        await WaitUntilStreamIsProcessingAsync();

        CountEvents(await QueryResultsAsync()).Should().BeLessThan(3);
        streaming.IsCompleted.Should().BeFalse();

        gate.SetResult();
        (await streaming.WaitAsync(TimeSpan.FromSeconds(10))).Should().Be(0);
        CountEvents(await QueryResultsAsync()).Should().Be(3);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(20_000)] // about 5 MB, so the client is still sending when the server fails
    public async Task Stream_ModelFails_FailsAndTheKeyCanBeUsedAgainAtOnce(int chunks)
    {
        _engines.BeforeChunk = (chunk, _) =>
            chunk == 1 ? Task.FromException(new InvalidOperationException("model\nbroke")) : Task.CompletedTask;

        (await StreamFileAsync(new byte[chunks * ServerChunkBytes])).Should().Be(1);
        Error.Output.Should().Contain("Server Error: ERROR: Processing the data failed: model broke")
            .And.NotContain("has processed all data");

        _engines.BeforeChunk = null;
        (await StreamFileAsync(new byte[ServerChunkBytes])).Should().Be(0);
        (await StreamFileAsync(new byte[2 * ServerChunkBytes])).Should().Be(0);
        CountEvents(await QueryResultsAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Stream_ServerStopsWhileProcessing_Fails()
    {
        _engines.BeforeChunk = (_, ct) => Task.Delay(Timeout.Infinite, ct);
        var streaming = StreamFileAsync(new byte[3 * ServerChunkBytes]);
        await WaitUntilStreamIsProcessingAsync();

        await _serverCts.CancelAsync();

        (await streaming.WaitAsync(TimeSpan.FromSeconds(10))).Should().Be(1);
        await _server.WaitAsync(TimeSpan.FromSeconds(10)); // a waiting client must not block the shutdown
        Error.Output.Should().Contain("Server Error: ERROR: The server was stopped");
    }

    [Fact]
    public async Task Stream_CancelledWhileTheServerIsProcessing_ReturnsZeroAndTheServerFinishes()
    {
        var gate = new TaskCompletionSource();
        _engines.BeforeChunk = (_, _) => gate.Task;
        using var cts = new CancellationTokenSource();
        var streaming = StreamFileAsync(new byte[3 * ServerChunkBytes], cts.Token);
        await WaitUntilStreamIsProcessingAsync();

        await cts.CancelAsync();

        (await streaming.WaitAsync(TimeSpan.FromSeconds(10))).Should().Be(0);
        Error.Output.Should().Contain("Streaming operation cancelled.").And.NotContain("has processed all data");

        // the server already has all data
        gate.SetResult();
        for (int i = 0; i < 100 && CountEvents(await QueryResultsAsync()) < 3; i++) await Task.Delay(50);
        CountEvents(await QueryResultsAsync()).Should().Be(3);
    }

    private static int CountEvents(string results) => results.Split("RESULT Event").Length - 1;

    private Task<int> StreamFileAsync(byte[] data, CancellationToken ct = default)
    {
        string path = Path.Combine(TestDirectory, "input.bin");
        File.WriteAllBytes(path, data);
        return App.RunAsync(["stream", "-t", "0", "-f", path, .. _connection], ct);
    }

    private async Task WaitUntilStreamIsProcessingAsync()
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            if (Error.Output.Contains("Waiting for the server")) return;
            await Task.Delay(20);
        }
        throw new TimeoutException("The command did not send its data.");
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

    /// <summary>Creates engines that record the values they receive and report an event for each chunk.</summary>
    private sealed class RecordingEngineFactory : IInferenceEngineFactory
    {
        public List<List<float>> Streams { get; } = [];

        /// <summary>Called with the index of each chunk before it is processed.</summary>
        public Func<int, CancellationToken, Task>? BeforeChunk { get; set; }

        public IInferenceEngine Create(StreamTime sessionStartTime)
        {
            var values = new List<float>();
            Streams.Add(values);
            return new Engine(values, sessionStartTime, BeforeChunk);
        }

        private sealed class Engine(List<float> values, StreamTime start, Func<int, CancellationToken, Task>? beforeChunk)
            : IInferenceEngine
        {
            private int _chunkIndex;

            public int InputDimension => 1;

            public async Task<ResultEntry[]> ClassifyAsync(PipelineChunk chunk, CancellationToken ct = default)
            {
                if (beforeChunk != null) await beforeChunk(_chunkIndex++, ct);
                values.AddRange(chunk.CurrentData.ToArray());
                return [new ResultEntry(new ClassificationClass("Event"), start, start, start, 1, Guid.NewGuid().ToString("N"))];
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
