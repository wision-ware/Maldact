using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Maldact.Backend.Diagnostics;
using Maldact.Backend.ML.Training.Data;
using Maldact.Backend.Server.Streaming;
using Maldact.Client.Indexing;
using Maldact.Client.Networking;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Results;
using Maldact.Core.Server.Authentication;

namespace Maldact.Tests.IntegrationTests;

/// <summary>
/// Trains a model on synthetic recordings, serves it, and checks that it finds the right events in a recording
/// it has not seen. Every step uses the real commands and a real server.
/// </summary>
[Collection("Integration")]
public sealed class EndToEndAccuracyIntegrationTests : IntegrationTestBase
{
    private const double RawSampleRateHz = 100.0;
    private const float EventAmplitude = 3f;
    private const float NoiseAmplitude = 0.5f;
    private const string UserKey = "user-token-abc";

    private sealed record Interval(string Class, double StartMs, double EndMs);

    public enum Scenario
    {
        CnnOneChannel, CnnTwoChannels, CnnThreeChannels, CnnFiveChannels, GruThreeChannels,
        HalvedSampleRate, FractionalSampleRate, DoubledSampleRate, TwoResamplingSteps,
        FixedNormalization, AutomaticZScore, AutomaticMinMax, TreeWithBackgroundClass
    }

    [Theory]
    [InlineData(Scenario.CnnOneChannel)]
    [InlineData(Scenario.CnnTwoChannels)]
    [InlineData(Scenario.CnnThreeChannels)]
    [InlineData(Scenario.CnnFiveChannels)]
    [InlineData(Scenario.GruThreeChannels)]
    [InlineData(Scenario.HalvedSampleRate)]
    [InlineData(Scenario.FractionalSampleRate)]
    [InlineData(Scenario.DoubledSampleRate)]
    [InlineData(Scenario.TwoResamplingSteps)]
    [InlineData(Scenario.FixedNormalization)]
    [InlineData(Scenario.AutomaticZScore)]
    [InlineData(Scenario.AutomaticMinMax)]
    [InlineData(Scenario.TreeWithBackgroundClass)]
    public async Task TrainedModel_WhenServed_FindsTheEventsOfAnUnseenRecording(Scenario scenario)
    {
        // arrange
        int channels = scenario switch
        {
            Scenario.CnnOneChannel => 1,
            Scenario.CnnThreeChannels or Scenario.GruThreeChannels => 3,
            Scenario.CnnFiveChannels => 5,
            _ => 2
        };
        PreprocessingStep[] pipeline = scenario switch
        {
            Scenario.HalvedSampleRate => [ResampleTo(50)],
            Scenario.FractionalSampleRate => [ResampleTo(30)],
            Scenario.DoubledSampleRate => [ResampleTo(200)],
            Scenario.TwoResamplingSteps => [ResampleTo(200), ResampleTo(40)],
            Scenario.FixedNormalization =>
                [Normalize(new() { Method = NormalizationOptions.NormalizationMethod.ZScore, Mean = 1f, StdDev = 1.5f })],
            Scenario.AutomaticZScore => [Normalize(new() { Method = NormalizationOptions.NormalizationMethod.ZScore })],
            Scenario.AutomaticMinMax => [Normalize(new() { Method = NormalizationOptions.NormalizationMethod.MinMax })],
            _ => []
        };
        ModelSpecification.AlgorithmType algorithm = scenario switch
        {
            Scenario.GruThreeChannels => ModelSpecification.AlgorithmType.Gru,
            Scenario.TreeWithBackgroundClass => ModelSpecification.AlgorithmType.TreeEnsemble,
            _ => ModelSpecification.AlgorithmType.Cnn
        };
        
        // without normalization, the second channel would hide the first one
        float secondChannelScale = scenario is Scenario.AutomaticZScore or Scenario.AutomaticMinMax ? 1000 : 1;

        // trees assign every window to a class, so their background must be labeled
        bool labelBackground = algorithm == ModelSpecification.AlgorithmType.TreeEnsemble;
        string[] classes = labelBackground ? ["Background", "Event"] : channels == 1 ? ["Event"] : ["Event", "Other"];

        string rawDirectory = Path.Combine(TestDirectory, "raw");
        Directory.CreateDirectory(rawDirectory);
        
        // validation must be longer than one read of the dataset, which is at most 8192 frames
        WriteRecording(rawDirectory, "train.bin", seconds: 120, channels, secondChannelScale, classes, seed: 1, out var trainEvents);
        WriteRecording(rawDirectory, "validation.bin", seconds: 180, channels, secondChannelScale, classes, seed: 2, out var validationEvents);
        WriteRecording(TestDirectory, "unseen.bin", seconds: 60, channels, secondChannelScale, classes, seed: 3, out var unseenEvents);

        var manifest = new DatasetManifest
        {
            DatasetName = scenario.ToString(),
            GlobalSampleRateHz = RawSampleRateHz,
            Classes = classes,
            TrainingStreams = [ToStream("train.bin", 120, trainEvents)],
            CrossValidationStreams = [ToStream("validation.bin", 180, validationEvents)]
        };
        await File.WriteAllTextAsync(Path.Combine(rawDirectory, DatasetBaker.DefaultManifestName),
            JsonSerializer.Serialize(manifest, DatasetJsonContext.Default.DatasetManifest));

        string contractPath = WriteConfigFile("contract.json", new PreprocessingContract
        {
            InputDimension = channels,
            InputSampleRate = RawSampleRateHz,
            Pipeline = pipeline.ToList(),
            FinalReshaping = new ReshapingOptions { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = channels }
        });
        string specificationPath = WriteConfigFile("model.json", new ModelSpecification
        {
            Name = scenario.ToString(),
            Algorithm = algorithm,
            InputDimension = channels,
            OutputDimension = classes.Length,
            WindowSize = labelBackground ? 10 : 40,
            WindowStride = labelBackground ? 5 : 20,
            Cnn = new CnnParameters { ChannelSizes = [8], KernelSize = 5, Stride = 1 },
            Gru = new GruParameters { HiddenSize = 16, NumLayers = 1, Dropout = 0 },
            Tree = new TreeParameters { EnsembleType = TreeParameters.TreeType.RandomForest, NumberOfTrees = 20, MaxDepth = 4 }
        });
        string trainingPath = WriteConfigFile("training.json", new TrainingConfiguration
        {
            MaxEpochs = 6, BatchSize = 32, BatchesPerEpoch = 30, LearningRate = 0.02, RandomSeed = 42
        });

        string processedDirectory = Path.Combine(TestDirectory, "processed");
        string artifactPath = Path.Combine(TestDirectory, "model.zip");
        string metricsPath = Path.Combine(TestDirectory, "metrics.json");

        // act
        (await App.RunAsync(["dataset", "process", rawDirectory, "--contract", contractPath, "--output", processedDirectory]))
            .Should().Be(0);
        (await App.RunAsync(["model", "train", processedDirectory, artifactPath, "--train-config", trainingPath,
            "--model-spec", specificationPath, "--metrics-log", metricsPath])).Should().Be(0);
        var found = await ServeAndClassifyAsync(artifactPath, Path.Combine(TestDirectory, "unseen.bin"));

        // assert: tuning saw correctly aligned data. The served result alone can look right without this.
        ReadBestTuningScore(metricsPath).Should().BeGreaterThan(0.95f, "the validation events are easy to find");

        // assert: the server reports exactly the events of the unseen recording. The background is not checked,
        // because its last interval is still open when the stream ends.
        var expectedEvents = unseenEvents.Where(e => e.Class != "Background").ToList();
        var foundEvents = found.Where(e => e.Class != "Background").ToList();
        foundEvents.Should().HaveCount(expectedEvents.Count);
        foreach (var expected in expectedEvents)
        {
            foundEvents.Where(e => e.Class == expected.Class).Select(e => IntersectionOverUnion(e, expected))
                .Should().Contain(overlap => overlap > 0.8, $"{expected} should be found at the right time");
        }
    }

    private static PreprocessingStep ResampleTo(double targetHz) => new()
    {
        Type = PreprocessingStep.PreprocessingStepType.Resampling,
        Resampling = new ResamplingOptions { TargetHz = targetHz }
    };

    private static PreprocessingStep Normalize(NormalizationOptions options) => new()
    {
        Type = PreprocessingStep.PreprocessingStepType.Normalization, Normalization = options
    };

    private static StreamManifest ToStream(string fileName, int seconds, IEnumerable<Interval> events) => new()
    {
        FileName = fileName,
        DurationMs = seconds * 1000,
        Events = events.Select(e => new EventManifest { ClassLabel = e.Class, StartMs = e.StartMs, EndMs = e.EndMs }).ToList()
    };

    /// <summary>
    /// Writes noise in which each event raises one channel. The other channels stay low, so a model that mixes up
    /// channels can't tell the classes apart. The recording starts and ends without an event.
    /// </summary>
    private static void WriteRecording(
        string directory, string fileName, int seconds, int channels, float secondChannelScale, string[] classes, int seed,
        out List<Interval> events)
    {
        var random = new Random(seed);
        string[] eventClasses = classes.Where(c => c != "Background").ToArray();
        events = [];

        double cursorMs = 2000;
        while (cursorMs < seconds * 1000 - 6000)
        {
            double endMs = cursorMs + random.Next(100, 250) * 10;
            string eventClass = eventClasses[events.Count % eventClasses.Length];
            events.Add(new Interval(eventClass, cursorMs, endMs));
            cursorMs = endMs + random.Next(150, 300) * 10;
        }

        int frames = (int)(seconds * RawSampleRateHz);
        var samples = new float[frames * channels];
        for (int frame = 0; frame < frames; frame++)
        {
            double timeMs = frame * 1000 / RawSampleRateHz;
            for (int channel = 0; channel < channels; channel++)
            {
                samples[frame * channels + channel] = (float)(random.NextDouble() * 2 - 1) * NoiseAmplitude;
            }
            foreach (var active in events.Where(e => e.StartMs <= timeMs && timeMs < e.EndMs))
            {
                samples[frame * channels + Array.IndexOf(eventClasses, active.Class)] += EventAmplitude;
            }
            if (channels > 1) samples[frame * channels + 1] *= secondChannelScale;
        }
        File.WriteAllBytes(Path.Combine(directory, fileName), MemoryMarshal.AsBytes(samples.AsSpan()).ToArray());

        if (!classes.Contains("Background")) return;
        
        var background = new List<Interval>();
        double backgroundStart = 0;
        foreach (var e in events)
        {
            background.Add(new Interval("Background", backgroundStart, e.StartMs));
            backgroundStart = e.EndMs;
        }
        background.Add(new Interval("Background", backgroundStart, seconds * 1000));
        events.AddRange(background);
    }

    /// <summary>Starts a server, streams a recording to it, and returns the events it reports.</summary>
    private async Task<List<Interval>> ServeAndClassifyAsync(string artifactPath, string recordingPath)
    {
        string serverConfigPath = WriteConfigFile("server.json", new ServerConfiguration
        {
            ServerId = "accuracy-test", AdminKeys = ["admin-token-xyz"], UserKeys = [UserKey]
        });
        int controlPort = GetFreePort();
        int streamingPort = GetFreePort();
        var connection = new ConnectionStateIndex
        {
            Host = "127.0.0.1", Port = controlPort, AuthToken = new AuthToken(UserKey)
        };

        // confirms the shutdown prompt
        Error.Input.PushKey(ConsoleKey.Y);
        Error.Input.PushKey(ConsoleKey.Enter);

        using var serverCts = new CancellationTokenSource();
        var serverTask = Task.Run(() => App.RunAsync(
            ["server", "start", controlPort.ToString(), streamingPort.ToString(), artifactPath, "--config", serverConfigPath],
            serverCts.Token));
        try
        {
            await using var client = await ConnectWhenReadyAsync(connection, serverTask);
            GlobalConnectionStateIndexManager.SetNewState(connection);

            (await App.RunAsync(["stream", "-t", "0", "-f", recordingPath])).Should().Be(0);
            await WaitForStreamToEndAsync(client);

            var response = await client.SendControlCommandAsync(new ResultsQueryServerCommand(new ResultQuery()));
            return Regex.Matches(response.Payload ?? "", @"\[S(\S+) ms - E(\S+) ms \|.*RESULT (\w+)")
                .Select(m => new Interval(
                    m.Groups[3].Value,
                    double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .ToList();
        }
        finally
        {
            await serverCts.CancelAsync();
            await serverTask;
        }
    }

    private static async Task<MaldactClient> ConnectWhenReadyAsync(ConnectionStateIndex connection, Task serverTask)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return await MaldactClient.ConnectAsync(connection);
            }
            catch (SocketException) when (attempt < 150 && !serverTask.IsCompleted)
            {
                await Task.Delay(100);
            }
        }
    }

    private static async Task WaitForStreamToEndAsync(MaldactClient client)
    {
        for (int attempt = 0; attempt < 150; attempt++)
        {
            var response = await client.SendControlCommandAsync(new StatusServerCommand());
            if (response.Payload is not null)
            {
                var metrics = DiagnosticMetricsSerializer.DeserializeFromString(response.Payload);
                if (metrics.Sessions.Any(s => s.State == SlotState.Inactive)) return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException("The server did not finish processing the stream.");
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static float ReadBestTuningScore(string metricsPath)
    {
        using var metrics = JsonDocument.Parse(File.ReadAllText(metricsPath));
        return metrics.RootElement.GetProperty("TuningMetrics").EnumerateArray()
            .Max(m => m.GetProperty("BestScore").GetSingle());
    }

    private static double IntersectionOverUnion(Interval a, Interval b)
    {
        double overlap = Math.Max(0, Math.Min(a.EndMs, b.EndMs) - Math.Max(a.StartMs, b.StartMs));
        return overlap / (a.EndMs - a.StartMs + b.EndMs - b.StartMs - overlap);
    }
}
