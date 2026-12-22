using FluentAssertions;
using Maldact.Backend.ML.Builders;
using Maldact.Backend.ML.Modules;
using Maldact.Backend.ML.Training.Loops;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML.Training;
using Moq;

namespace Maldact.Tests.BackendTests.MLTests.TrainingTests.LoopsTests;

public class TreeTrainingLoopTests
{
    private readonly Mock<IFormattedLabeledTrainingDataLoader> _mockDataLoader = new();

    [Theory]
    [InlineData(TreeTrainingLoop.TreeType.RandomForest)]
    [InlineData(TreeTrainingLoop.TreeType.XgBoost)]
    public async Task RunAsync_OverlappingAndBackgroundWindows_ScoresClassesIndependently(TreeTrainingLoop.TreeType type)
    {
        // arrange: class c is active when feature c is high
        SetupData(CreateBatch(numClasses: 2, (x, c) => x[c] > 0.5f));

        // act
        var parameters = await CreateLoop(type, numClasses: 2).RunAsync(_mockDataLoader.Object);

        // assert
        var scores = Predict(parameters, numClasses: 2, [0.1f, 0.1f], [0.9f, 0.1f], [0.1f, 0.9f], [0.9f, 0.9f]);

        scores[0].Should().OnlyContain(p => p < 0.2f, "background belongs to no class");
        scores[1][0].Should().BeGreaterThan(0.8f);
        scores[1][1].Should().BeLessThan(0.2f);
        scores[2][0].Should().BeLessThan(0.2f);
        scores[2][1].Should().BeGreaterThan(0.8f);
        scores[3].Should().OnlyContain(p => p > 0.8f, "overlapping events must both be detected");

        // once to read the number of features, once to train
        _mockDataLoader.Verify(d => d.GenerateBatches(), Times.Exactly(2));
    }

    [Theory]
    [InlineData(TreeTrainingLoop.TreeType.RandomForest)]
    [InlineData(TreeTrainingLoop.TreeType.XgBoost)]
    public async Task RunAsync_ClassWithSingleLabelValue_PredictsThatValue(TreeTrainingLoop.TreeType type)
    {
        // arrange: class 1 is never active, class 2 always is
        SetupData(CreateBatch(numClasses: 3, (x, c) => c == 2 || (c == 0 && x[0] > 0.5f)));

        // act
        var parameters = await CreateLoop(type, numClasses: 3).RunAsync(_mockDataLoader.Object);

        // assert
        var scores = Predict(parameters, numClasses: 3, [0f, 0f], [0.1f, 0.1f], [0.9f, 0.9f]);

        scores.Should().OnlyContain(s => s[1] == 0f && s[2] == 1f);
        scores[1][0].Should().BeLessThan(0.2f);
        scores[2][0].Should().BeGreaterThan(0.8f);
    }

    [Theory]
    [InlineData(TreeTrainingLoop.TreeType.RandomForest)]
    [InlineData(TreeTrainingLoop.TreeType.XgBoost)]
    public async Task RunAsync_SingleClass_SeparatesItFromBackground(TreeTrainingLoop.TreeType type)
    {
        // arrange
        SetupData(CreateBatch(numClasses: 1, (x, _) => x[0] > 0.5f));

        // act
        var parameters = await CreateLoop(type, numClasses: 1).RunAsync(_mockDataLoader.Object);

        // assert
        var scores = Predict(parameters, numClasses: 1, [0.1f, 0.5f], [0.9f, 0.5f]);

        scores[0][0].Should().BeLessThan(0.2f);
        scores[1][0].Should().BeGreaterThan(0.8f);
    }

    [Fact]
    public async Task RunAsync_ValidationLoss_IsAveragedOverWindowsAndClasses()
    {
        // arrange: every class has a single label value, so the predictions are exactly 0 and 1
        var training = CreateBatch(numClasses: 2, (_, c) => c == 1);
        var validation = CreateBatch(numClasses: 2, (_, _) => true); // class 0 is always wrong
        var reported = new List<EpochMetrics>();
        var progress = new Mock<IProgress<EpochMetrics>>();
        progress.Setup(p => p.Report(It.IsAny<EpochMetrics>())).Callback<EpochMetrics>(reported.Add);

        SetupData(training, validation);

        // act
        await CreateLoop(TreeTrainingLoop.TreeType.RandomForest, numClasses: 2)
            .RunAsync(_mockDataLoader.Object, progress.Object);

        // assert: a certain but wrong prediction costs -ln(1e-7), a right one costs nothing
        reported.Last().ValLoss.Should().BeApproximately(-Math.Log(1e-7) / 2, 1e-3);
    }

    [Fact]
    public async Task RunAsync_NoValidationWindows_ReportsZeroLoss()
    {
        // arrange
        _mockDataLoader.Setup(d => d.GenerateBatches()).Returns([CreateBatch(numClasses: 2, (x, c) => x[c] > 0.5f)]);
        _mockDataLoader.Setup(d => d.GetValidationBatches()).Returns([]);
        var progress = new Mock<IProgress<EpochMetrics>>();

        // act
        await CreateLoop(TreeTrainingLoop.TreeType.RandomForest, numClasses: 2)
            .RunAsync(_mockDataLoader.Object, progress.Object);

        // assert
        progress.Verify(p => p.Report(It.Is<EpochMetrics>(m => m.Epoch == 1 && m.ValLoss == 0)), Times.Once);
    }

    [Fact]
    public async Task RunAsync_ProgressReporting_CallsReportOnStartAndFinish()
    {
        // arrange
        var sut = new TreeTrainingLoop
        {
            EnsembleType = TreeTrainingLoop.TreeType.RandomForest,
            NumberOfTrees = 1,
            MaxDepth = 1,
            NumClasses = 2
        };

        var dummyBatch = new FormattedLabeledBatch
        {
            FlattenedFeatures = new float[] { 0f, 0f }, // 2 rows, 1 feature
            FeatureShape = new long[] { 2, 1 },
            FlattenedTargets = new float[] { 1f, 0f,   0f, 1f }, // Row 1 = Class 0, Row 2 = Class 1
            TargetShape = new long[] { 2, 2 }
        };

        _mockDataLoader.Setup(d => d.GenerateBatches()).Returns(new[] { dummyBatch });
        _mockDataLoader.Setup(d => d.GetValidationBatches()).Returns(new[] { dummyBatch });

        var progressMock = new Mock<IProgress<EpochMetrics>>();
        var reportedMetrics = new List<EpochMetrics>();
        progressMock.Setup(p => p.Report(It.IsAny<EpochMetrics>()))
                    .Callback<EpochMetrics>(m => reportedMetrics.Add(m));

        // act
        await sut.RunAsync(_mockDataLoader.Object, progressMock.Object, CancellationToken.None);

        // assert
        reportedMetrics.Should().HaveCountGreaterThanOrEqualTo(2);
        reportedMetrics.First().Epoch.Should().Be(0);
        reportedMetrics.Last().Epoch.Should().Be(1);
    }

    [Fact]
    public void TreePrediction_Initialization_HasEmptyProbabilities()
    {
        // arrange & act
        var prediction = new TreePrediction();

        // assert
        prediction.Probabilities.Should().NotBeNull().And.BeEmpty();
    }

    // --- HELPERS ---

    private static TreeTrainingLoop CreateLoop(TreeTrainingLoop.TreeType type, int numClasses) => new()
    {
        EnsembleType = type,
        NumberOfTrees = 20,
        MaxDepth = 3,
        NumClasses = numClasses,
        Seed = 42
    };

    private void SetupData(FormattedLabeledBatch training, FormattedLabeledBatch? validation = null)
    {
        _mockDataLoader.Setup(d => d.GenerateBatches()).Returns([training]);
        _mockDataLoader.Setup(d => d.GetValidationBatches()).Returns([validation ?? training]);
    }

    /// <summary>Creates 400 windows with two features that are spread evenly from 0 to 1.</summary>
    private static FormattedLabeledBatch CreateBatch(int numClasses, Func<float[], int, bool> isActive)
    {
        const int steps = 20;
        var rows = (from i in Enumerable.Range(0, steps)
                    from j in Enumerable.Range(0, steps)
                    select new[] { i / (steps - 1f), j / (steps - 1f) }).ToArray();

        return new FormattedLabeledBatch
        {
            FlattenedFeatures = rows.SelectMany(x => x).ToArray(),
            FeatureShape = [rows.Length, 2],
            FlattenedTargets = rows
                .SelectMany(x => Enumerable.Range(0, numClasses).Select(c => isActive(x, c) ? 1f : 0f))
                .ToArray(),
            TargetShape = [rows.Length, numClasses]
        };
    }

    /// <summary>Runs the saved model through the real inference engine, with one frame per window.</summary>
    private static float[][] Predict(IModelParameters parameters, int numClasses, params float[][] frames)
    {
        var specification = new ModelSpecification
        {
            Algorithm = ModelSpecification.AlgorithmType.TreeEnsemble,
            InputDimension = 2,
            OutputDimension = numClasses,
            WindowSize = 1,
            WindowStride = 1
        };

        using var engine = parameters.GetRawInference(specification);
        using var chunk = new PipelineChunk(frames, 2);
        engine.Classify(chunk);

        return chunk.CurrentData.ToArray().Chunk(numClasses).ToArray();
    }
}
