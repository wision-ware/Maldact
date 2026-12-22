using System.Runtime.InteropServices;
using System.Text.Json;
using FluentAssertions;
using Maldact.Backend.ML.Training.Data;
using Maldact.Common.Configuration.Extensions;
using Maldact.Core.Config.ConfigDefinitions;
using static Maldact.Core.Config.ConfigDefinitions.NormalizationOptions;
using static Maldact.Core.Config.ConfigDefinitions.PreprocessingStep;

namespace Maldact.Tests.BackendTests.MLTests.TrainingTests.DataTests;

/// <summary>Tests <see cref="NormalizationFitter"/>, alone and as part of <see cref="DatasetBaker"/>.</summary>
public sealed class NormalizationFitterTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("Maldact_FitterTests_").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task FitAsync_ZScore_MeasuresEachFeatureOverAllRecordings()
    {
        // feature 0: 0, 2, 4, 6. feature 1: 100, 100, 300, 300.
        string[] recordings = [Write("a.bin", 0, 100, 2, 100), Write("b.bin", 4, 300, 6, 300)];

        var fitted = await FitSingleAsync(new() { Method = NormalizationMethod.ZScore }, recordings, channels: 2);

        fitted.FeatureMeans.Should().Equal(3, 200);
        fitted.FeatureStdDevs![0].Should().BeApproximately(MathF.Sqrt(5), 1e-5f);
        fitted.FeatureStdDevs[1].Should().BeApproximately(100, 1e-4f);
    }

    [Fact]
    public async Task FitAsync_MinMax_MeasuresEachFeatureOverAllRecordings()
    {
        string[] recordings = [Write("a.bin", 0, -100, 2, -50), Write("b.bin", -4, 300, 1, 200)];

        var fitted = await FitSingleAsync(new() { Method = NormalizationMethod.MinMax }, recordings, channels: 2);

        fitted.FeatureMins.Should().Equal(-4, -100);
        fitted.FeatureMaxes.Should().Equal(2, 300);
    }

    [Fact]
    public async Task FitAsync_LongRecordings_MatchesTheTextbookFormulaAndIsRepeatable()
    {
        // several chunks per recording, and an offset that is large compared to the spread
        var random = new Random(3);
        float[][] data = Enumerable.Range(0, 5)
            .Select(i => Enumerable.Range(0, 9000 + i).Select(_ => 5000 + (float)random.NextDouble()).ToArray()).ToArray();
        string[] recordings = data.Select((values, i) => Write($"{i}.bin", values)).ToArray();
        double mean = data.SelectMany(d => d).Average(v => (double)v);
        double stdDev = Math.Sqrt(data.SelectMany(d => d).Average(v => (v - mean) * (v - mean)));

        var first = await FitSingleAsync(new() { Method = NormalizationMethod.ZScore }, recordings);
        var second = await FitSingleAsync(new() { Method = NormalizationMethod.ZScore }, recordings);

        first.FeatureMeans![0].Should().BeApproximately((float)mean, 1e-3f);
        first.FeatureStdDevs![0].Should().BeApproximately((float)stdDev, 1e-5f);
        second.Should().BeEquivalentTo(first);
    }

    [Fact]
    public async Task FitAsync_SomeValuesAreSet_KeepsThem()
    {
        string[] recordings = [Write("a.bin", 1, 2, 3)];

        var minMax = await FitSingleAsync(new() { Method = NormalizationMethod.MinMax, MinBound = -10 }, recordings);
        var zScore = await FitSingleAsync(new() { Method = NormalizationMethod.ZScore, FeatureStdDevs = [7] }, recordings);
        
        minMax.MinBound.Should().Be(-10);
        minMax.FeatureMins.Should().BeNull();
        minMax.FeatureMaxes.Should().Equal(3);
        zScore.FeatureMeans.Should().Equal(2);
        zScore.FeatureStdDevs.Should().Equal(7);
    }

    [Fact]
    public async Task FitAsync_NothingIsMissing_ReturnsTheContractWithoutReadingRecordings()
    {
        var contract = Contract(1, Normalize(new() { Method = NormalizationMethod.ZScore, Mean = 1, StdDev = 2 }));

        var fitted = await NormalizationFitter.FitAsync(contract, ["does-not-exist.bin"], -1);

        fitted.Should().BeSameAs(contract);
    }

    [Fact]
    public async Task FitAsync_SeveralSteps_FitsEachToTheOutputOfTheStepsBefore()
    {
        // 0 and 10 become 0 and 1, then 0 and 5
        var contract = Contract(1,
            Normalize(new() { Method = NormalizationMethod.MinMax }),
            new() { Type = PreprocessingStepType.Rescaling, Rescaling = new() { Method = RescalingOptions.RescalingMethod.Linear, Multiplier = 5 } },
            Normalize(new() { Method = NormalizationMethod.ZScore }));

        var fitted = await NormalizationFitter.FitAsync(contract, [Write("a.bin", 0, 10)], -1);

        fitted.Pipeline[0].Normalization!.FeatureMaxes.Should().Equal(10);
        fitted.Pipeline[2].Normalization!.FeatureMeans.Should().Equal(2.5f);
        fitted.Pipeline[2].Normalization!.FeatureStdDevs.Should().Equal(2.5f);
        contract.NeedsStatistics().Should().BeTrue("the given contract must not be changed");
        fitted.NeedsStatistics().Should().BeFalse();
    }

    [Fact]
    public async Task FitAsync_StepBeforeChangesTheDimension_FitsTheNewFeatures()
    {
        var contract = Contract(1,
            new() { Type = PreprocessingStepType.FourierTransform, Fft = new() { WindowSize = 4, NumberOfFrequenciesToKeep = 3 } },
            Normalize(new() { Method = NormalizationMethod.MinMax }));

        var fitted = await NormalizationFitter.FitAsync(contract, [Write("a.bin", 1, 2, 3, 4, 5, 6)], -1);

        fitted.Pipeline[1].Normalization!.FeatureMaxes.Should().HaveCount(3);
    }

    [Fact]
    public async Task FitAsync_NanAndInfiniteValues_AreIgnored()
    {
        string[] recordings = [Write("a.bin", float.NaN, 1, float.PositiveInfinity), Write("b.bin", float.NegativeInfinity, 3)];

        var minMax = await FitSingleAsync(new() { Method = NormalizationMethod.MinMax }, recordings);
        var zScore = await FitSingleAsync(new() { Method = NormalizationMethod.ZScore }, recordings);

        minMax.FeatureMins.Should().Equal(1);
        minMax.FeatureMaxes.Should().Equal(3);
        zScore.FeatureMeans.Should().Equal(2);
        zScore.FeatureStdDevs.Should().Equal(1);
    }

    [Fact]
    public async Task FitAsync_FeatureWithoutFiniteValues_ThrowsInvalidDataException()
    {
        string[] recordings = [Write("a.bin", 1, float.NaN, 2, float.NaN)];

        await FluentActions.Awaiting(() => FitSingleAsync(new() { Method = NormalizationMethod.ZScore }, recordings, channels: 2))
            .Should().ThrowAsync<InvalidDataException>().WithMessage("*feature 1*step 1*");
    }

    [Theory]
    [InlineData(NormalizationMethod.MinMax)]
    [InlineData(NormalizationMethod.ZScore)]
    public async Task ProcessDatasetAsync_MissingValues_ScalesAllDataWithTheTrainingRecordingsAndStoresTheValues(
        NormalizationMethod method)
    {
        // arrange: a short recording, one longer than a chunk, and validation data in another range
        float[] longRecording = Enumerable.Range(0, 5000).Select(i => i < 4500 ? 0f : 10f).ToArray();
        float[] validation = [0, 1000];
        Write("train1.bin", 0, 10);
        Write("train2.bin", longRecording);
        Write("validation.bin", validation);
        StreamManifest Stream(string name, int frames) => new() { FileName = name, DurationMs = frames * 10 };
        await File.WriteAllTextAsync(Path.Combine(_directory, DatasetBaker.DefaultManifestName), JsonSerializer.Serialize(
            new DatasetManifest
            {
                DatasetName = "ranges", GlobalSampleRateHz = 100, Classes = ["event"],
                TrainingStreams = [Stream("train1.bin", 2), Stream("train2.bin", 5000)],
                CrossValidationStreams = [Stream("validation.bin", 2)]
            }, DatasetJsonContext.Default.DatasetManifest));
        string target = Path.Combine(_directory, "processed");

        // act
        await new DatasetBaker().ProcessDatasetAsync(_directory, target, Contract(1, Normalize(new() { Method = method })), -1);

        // assert
        double mean = 501 * 10 / 5002.0;
        double stdDev = Math.Sqrt(501 * 100 / 5002.0 - mean * mean);
        float Scale(float value) => (float)(method == NormalizationMethod.MinMax ? value / 10 : (value - mean) / stdDev);

        Read(Path.Combine(target, "train1.bin")).Should().Equal([Scale(0), Scale(10)], IsClose);
        Read(Path.Combine(target, "train2.bin")).Should().Equal(longRecording.Select(Scale), IsClose);
        Read(Path.Combine(target, "validation.bin")).Should().Equal(validation.Select(Scale), IsClose);

        using var dataset = await ManifestDataset.LoadAsync(target, rngSeed: 42);
        var stored = dataset.Preprocessing!.Pipeline.Single().Normalization!;
        (method == NormalizationMethod.MinMax ? stored.FeatureMaxes : stored.FeatureMeans)
            .Should().Equal([method == NormalizationMethod.MinMax ? 10 : (float)mean], IsClose);
    }

    private static bool IsClose(float a, float b) => Math.Abs(a - b) < 1e-3f;

    private static async Task<NormalizationOptions> FitSingleAsync(
        NormalizationOptions options, IReadOnlyList<string> recordings, int channels = 1) =>
        (await NormalizationFitter.FitAsync(Contract(channels, Normalize(options)), recordings, -1)).Pipeline[0].Normalization!;

    private static PreprocessingContract Contract(int channels, params PreprocessingStep[] steps) => new()
    {
        InputDimension = channels, InputSampleRate = 100, Pipeline = steps.ToList(),
        FinalReshaping = new() { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = channels }
    };

    private static PreprocessingStep Normalize(NormalizationOptions options) =>
        new() { Type = PreprocessingStepType.Normalization, Normalization = options };

    private string Write(string fileName, params float[] values)
    {
        string path = Path.Combine(_directory, fileName);
        File.WriteAllBytes(path, MemoryMarshal.AsBytes(values.AsSpan()).ToArray());
        return path;
    }

    private static float[] Read(string path) => MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(path)).ToArray();
}
