using System.Text.Json;
using FluentAssertions;
using Maldact.Backend.ML.Training.Data;
using Maldact.Core.Config.ConfigDefinitions;

namespace Maldact.Tests.BackendTests.MLTests.TrainingTests.DataTests;

/// <summary>Tests <see cref="DatasetBaker"/>.</summary>
public sealed class DatasetBakerTests : IDisposable
{
    private readonly string _testWorkspaceRoot;
    private readonly string _sourceDirectory;
    private readonly string _targetDirectory;
    private readonly PreprocessingContract _validContract;

    public DatasetBakerTests()
    {
        _testWorkspaceRoot = Path.Combine(Path.GetTempPath(), $"Maldact_BakerTests_{Guid.NewGuid():N}");
        _sourceDirectory = Path.Combine(_testWorkspaceRoot, "raw");
        _targetDirectory = Path.Combine(_testWorkspaceRoot, "baked");

        Directory.CreateDirectory(_sourceDirectory);

        _validContract = new PreprocessingContract
        {
            InputDimension = 4,
            InputSampleRate = 100.0,
            FinalReshaping = new ReshapingOptions { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = 4 }
        };
    }

    public void Dispose()
    {
        if (Directory.Exists(_testWorkspaceRoot))
        {
            try { Directory.Delete(_testWorkspaceRoot, recursive: true); } catch { /* sweep file locks silently */ }
        }
    }

    [Fact]
    public async Task ProcessDatasetAsync_MissingSourceManifest_ThrowsFileNotFoundException()
    {
        // arrange
        var baker = new DatasetBaker();

        // act & assert
        await FluentActions.Awaiting(() => baker.ProcessDatasetAsync(_sourceDirectory, _targetDirectory, _validContract, 2))
            .Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task ProcessDatasetAsync_ValidWorkspace_ExecutesBakingAndOutputsStampedManifest()
    {
        // arrange
        var trainFile = "train_session_01.dat";
        var cvFile = "cv_session_01.dat";
        
        var rawTrainPath = Path.Combine(_sourceDirectory, trainFile);
        var rawCvPath = Path.Combine(_sourceDirectory, cvFile);

        float[] dummyData = [1.0f, 2.0f, 3.0f, 4.0f, 5.0f, 6.0f, 7.0f, 8.0f];
        byte[] rawBytes = new byte[dummyData.Length * sizeof(float)];
        Buffer.BlockCopy(dummyData, 0, rawBytes, 0, rawBytes.Length);
        
        await File.WriteAllBytesAsync(rawTrainPath, rawBytes);
        await File.WriteAllBytesAsync(rawCvPath, rawBytes);

        var manifestPayload = new DatasetManifest
        {
            DatasetName = "Alpha_Test_Set",
            GlobalSampleRateHz = 100.0,
            Classes = ["nominal", "anomaly"],
            TrainingStreams = [new StreamManifest { FileName = trainFile, DurationMs = 80.0 }],
            CrossValidationStreams = [new StreamManifest { FileName = cvFile, DurationMs = 80.0 }]
        };

        string manifestJson = JsonSerializer.Serialize(manifestPayload, DatasetJsonContext.Default.DatasetManifest);
        await File.WriteAllTextAsync(Path.Combine(_sourceDirectory, "dataset.json"), manifestJson);

        var baker = new DatasetBaker();

        // act
        await baker.ProcessDatasetAsync(_sourceDirectory, _targetDirectory, _validContract, maxDegreeOfParallelism: 4);

        // assert
        File.Exists(Path.Combine(_targetDirectory, trainFile)).Should().BeTrue("the training worker stream must output target binary arrays.");
        File.Exists(Path.Combine(_targetDirectory, cvFile)).Should().BeTrue("the cross-validation worker stream must output target binary arrays.");
        
        string resultManifestPath = Path.Combine(_targetDirectory, "dataset.processed.json");
        File.Exists(resultManifestPath).Should().BeTrue("the orchestrator must serialize the final processed output configuration manifest.");

        string processedJson = await File.ReadAllTextAsync(resultManifestPath);
        var validatedResult = JsonSerializer.Deserialize(processedJson, DatasetJsonContext.Default.DatasetManifest);
        
        validatedResult.Should().NotBeNull();
        validatedResult!.TrainingReady.Should().BeTrue("the preprocessing contract metadata stamp must clear readiness evaluation checks.");
        validatedResult.Preprocessing!.InputDimension.Should().Be(4);
    }

    [Fact]
    public async Task ProcessDatasetAsync_UndefinedContractInputDimension_ThrowsInvalidOperationException()
    {
        // arrange
        var invalidContract = _validContract with { InputDimension = null };
        var baker = new DatasetBaker();

        // act & assert
        await FluentActions.Awaiting(() => baker.ProcessDatasetAsync(_sourceDirectory, _targetDirectory, invalidContract, 2))
            .Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(50)]
    [InlineData(30)]
    [InlineData(99)]
    [InlineData(200)]
    [InlineData(1000)]
    public async Task ProcessDatasetAsync_Resampling_KeepsEventsAlignedWithTheData(double targetHz)
    {
        // arrange: the signal is 1 during both events. The second one lasts until the end of the recording.
        await WriteStepDatasetAsync(sampleRateHz: 100);

        // act
        await new DatasetBaker().ProcessDatasetAsync(_sourceDirectory, _targetDirectory, ResamplingContract(100, targetHz), 2);

        // assert
        using var dataset = await ManifestDataset.LoadAsync(_targetDirectory, rngSeed: 42);
        dataset.SampleRateHz.Should().Be(targetHz);

        double frameMs = 1000 / targetHz;
        var windowDuration = TimeSpan.FromSeconds(10 / targetHz);
        var windows = dataset.GetSequentialWindows(windowDuration, windowDuration).ToList();
        windows.Sum(w => w.Features.Length).Should().BeInRange(
            (int)(10 * targetHz) - 20, (int)(10 * targetHz), "at most the last two windows may be incomplete");

        foreach (var window in windows)
        {
            for (int i = 0; i < window.Features.Length; i++)
            {
                double timeMs = window.StartOffset.TotalMilliseconds + i * frameMs;
                bool isLabeled = window.GroundTruthEvents.Any(e =>
                    e.StartOffset.TotalMilliseconds <= timeMs && timeMs < e.EndOffset.TotalMilliseconds);
                bool isNearEdge = new[] { 2000, 4000, 9000 }.Any(edge => Math.Abs(timeMs - edge) <= Math.Max(frameMs, 10) + 1e-6);
                if (!isNearEdge) (window.Features[i][0] > 0.5f).Should().Be(isLabeled, $"of the label at {timeMs} ms");
            }
        }

        // random windows must not read past the end either
        FluentActions.Invoking(() =>
        {
            for (int i = 0; i < 2000; i++) dataset.GetRandomTrainingWindow(windowDuration);
        }).Should().NotThrow();
    }

    [Fact]
    public async Task ProcessDatasetAsync_ResamplingFromAnotherRateThanTheDataset_ThrowsInvalidDataException()
    {
        await WriteStepDatasetAsync(sampleRateHz: 100);

        await FluentActions.Awaiting(() => new DatasetBaker()
                .ProcessDatasetAsync(_sourceDirectory, _targetDirectory, ResamplingContract(200, 50), 2))
            .Should().ThrowAsync<InvalidDataException>().WithMessage("*200 Hz*100 Hz*");
    }

    [Fact]
    public async Task ProcessDatasetAsync_WithoutResampling_KeepsDataRateDurationsAndEvents()
    {
        await WriteStepDatasetAsync(sampleRateHz: 100);
        var contract = ResamplingContract(100, 50) with { Pipeline = [] };

        await new DatasetBaker().ProcessDatasetAsync(_sourceDirectory, _targetDirectory, contract, 2);

        var raw = await ReadManifestAsync(_sourceDirectory, DatasetBaker.DefaultManifestName);
        var processed = await ReadManifestAsync(_targetDirectory, DatasetBaker.BakedManifestName);
        processed.Should().BeEquivalentTo(raw, options => options.Excluding(m => m.Preprocessing).Excluding(m => m.TrainingReady));
        (await File.ReadAllBytesAsync(Path.Combine(_targetDirectory, "cv.bin")))
            .Should().Equal(await File.ReadAllBytesAsync(Path.Combine(_sourceDirectory, "cv.bin")));
    }

    private static PreprocessingContract ResamplingContract(double inputHz, double targetHz) => new()
    {
        InputDimension = 1,
        InputSampleRate = inputHz,
        Pipeline =
        [
            new PreprocessingStep
            {
                Type = PreprocessingStep.PreprocessingStepType.Resampling,
                Resampling = new ResamplingOptions { TargetHz = targetHz }
            }
        ],
        FinalReshaping = new ReshapingOptions { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = 1 }
    };

    /// <summary>Writes two identical 10-second recordings with events at 2-4 s and 9-10 s.</summary>
    private async Task WriteStepDatasetAsync(int sampleRateHz)
    {
        float[] samples = Enumerable.Range(0, 10 * sampleRateHz)
            .Select(i => i * 1000 / sampleRateHz is >= 2000 and < 4000 or >= 9000 ? 1f : 0f).ToArray();
        byte[] bytes = new byte[samples.Length * sizeof(float)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        await File.WriteAllBytesAsync(Path.Combine(_sourceDirectory, "train.bin"), bytes);
        await File.WriteAllBytesAsync(Path.Combine(_sourceDirectory, "cv.bin"), bytes);

        StreamManifest Stream(string fileName) => new()
        {
            FileName = fileName,
            DurationMs = 10_000,
            Events =
            [
                new EventManifest { ClassLabel = "event", StartMs = 2000, EndMs = 4000 },
                new EventManifest { ClassLabel = "event", StartMs = 9000, EndMs = 10_000 }
            ]
        };
        var manifest = new DatasetManifest
        {
            DatasetName = "steps", GlobalSampleRateHz = sampleRateHz, Classes = ["event"],
            TrainingStreams = [Stream("train.bin")], CrossValidationStreams = [Stream("cv.bin")]
        };
        await File.WriteAllTextAsync(Path.Combine(_sourceDirectory, DatasetBaker.DefaultManifestName),
            JsonSerializer.Serialize(manifest, DatasetJsonContext.Default.DatasetManifest));
    }

    private static async Task<DatasetManifest> ReadManifestAsync(string directory, string fileName) =>
        JsonSerializer.Deserialize(
            await File.ReadAllTextAsync(Path.Combine(directory, fileName)), DatasetJsonContext.Default.DatasetManifest)!;
}
