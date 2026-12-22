using FluentAssertions;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using static Maldact.Core.Config.ConfigDefinitions.PreprocessingStep;

namespace Maldact.Tests.BackendTests.PreprocessingTests.PipelinesTests;

/// <summary>
/// Checks that preprocessing doesn't depend on how a stream is split into chunks. Training uses thousands of frames
/// per chunk and the server uses 64, so a difference here means that a model is served other data than it learned from.
/// </summary>
public class PipelineChunkingTests
{
    private const int Channels = 3;
    private const int Frames = 1000;

    private static readonly Dictionary<string, PreprocessingStep[]> Pipelines = new()
    {
        ["forward fill"] = [Impute(ImputationOptions.ImputationMethod.ForwardFill)],
        ["zero fill"] = [Impute(ImputationOptions.ImputationMethod.ZeroFill)],
        ["moving average"] = [Smooth(SmoothingOptions.SmoothingMethod.MovingAverage)],
        ["exponential smoothing"] = [Smooth(SmoothingOptions.SmoothingMethod.ExponentialSmoothing)],
        ["downsampling"] = [Resample(50)],
        ["fractional downsampling"] = [Resample(30)],
        ["upsampling"] = [Resample(250)],
        ["fixed min-max"] =
        [
            Normalize(new() { Method = NormalizationOptions.NormalizationMethod.MinMax, MinBound = -2, MaxBound = 2 })
        ],
        ["fixed z-score"] =
        [
            Normalize(new() { Method = NormalizationOptions.NormalizationMethod.ZScore, Mean = 0.5f, StdDev = 2 })
        ],
        ["min-max per feature"] =
        [
            Normalize(new()
            {
                Method = NormalizationOptions.NormalizationMethod.MinMax, FeatureMins = [-2, -1, 0], FeatureMaxes = [2, 3, 1]
            })
        ],
        ["z-score per feature"] =
        [
            Normalize(new()
            {
                Method = NormalizationOptions.NormalizationMethod.ZScore, FeatureMeans = [0, 1, 2], FeatureStdDevs = [1, 2, 3]
            })
        ],
        ["fft"] =
        [
            new() { Type = PreprocessingStepType.FourierTransform, Fft = new() { WindowSize = 16, NumberOfFrequenciesToKeep = 4 } }
        ],
        ["all combined"] =
        [
            Impute(ImputationOptions.ImputationMethod.ForwardFill),
            Resample(40),
            Smooth(SmoothingOptions.SmoothingMethod.MovingAverage),
            new() { Type = PreprocessingStepType.Rescaling, Rescaling = new() { Method = RescalingOptions.RescalingMethod.Logarithmic } },
            new() { Type = PreprocessingStepType.FourierTransform, Fft = new() { WindowSize = 8, NumberOfFrequenciesToKeep = 3 } }
        ]
    };

    public static IEnumerable<object[]> PipelinesAndChunkSizes() =>
        from pipeline in Pipelines.Keys
        from chunkSize in new[] { 1, 7, 64 }
        select new object[] { pipeline, chunkSize };

    [Theory]
    [MemberData(nameof(PipelinesAndChunkSizes))]
    public void Process_InSmallChunks_GivesTheSameOutputAsInOneChunk(string pipeline, int chunkSize)
    {
        var random = new Random(7);
        float[] input = Enumerable.Range(0, Frames * Channels)
            .Select(i => i % 97 == 0 ? float.NaN : (float)(random.NextDouble() * 4 - 2))
            .ToArray();
        if (!pipeline.Contains("fill") && pipeline != "all combined") input = input.Select(v => float.IsNaN(v) ? 0 : v).ToArray();

        float[] expected = Run(pipeline, input, Frames);
        float[] actual = Run(pipeline, input, chunkSize);

        expected.Should().NotBeEmpty();
        actual.Should().Equal(expected, (a, b) => Math.Abs(a - b) < 1e-4f);
    }

    private static float[] Run(string pipeline, float[] input, int chunkSize)
    {
        PreprocessingStep[] steps = Pipelines[pipeline];
        int outputDimension = steps[^1].Fft is { } fft ? Channels * fft.NumberOfFrequenciesToKeep!.Value : Channels;
        var preprocessor = new PreprocessingContract
        {
            InputDimension = Channels,
            InputSampleRate = 100,
            Pipeline = steps.ToList(),
            FinalReshaping = new() { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = outputDimension }
        }.BuildPipeline();

        var output = new List<float>();
        foreach (float[][] frames in input.Chunk(Channels).Chunk(chunkSize))
        {
            using var chunk = new PipelineChunk(frames, Channels);
            preprocessor.Process(chunk);
            output.AddRange(chunk.CurrentData.ToArray());
        }
        return output.ToArray();
    }

    private static PreprocessingStep Impute(ImputationOptions.ImputationMethod method) =>
        new() { Type = PreprocessingStepType.Imputation, Imputation = new() { Method = method } };

    private static PreprocessingStep Smooth(SmoothingOptions.SmoothingMethod method) =>
        new() { Type = PreprocessingStepType.Smoothing, Smoothing = new() { Method = method, WindowSize = 5 } };

    private static PreprocessingStep Resample(double targetHz) =>
        new() { Type = PreprocessingStepType.Resampling, Resampling = new() { TargetHz = targetHz } };

    private static PreprocessingStep Normalize(NormalizationOptions options) =>
        new() { Type = PreprocessingStepType.Normalization, Normalization = options };
}
