using FluentAssertions;
using Maldact.Backend.ML.Builders;
using Maldact.Backend.ML.Inference;
using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Modules;
using Maldact.Backend.Preprocessing.DSPs;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.Data;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Inference;
using Maldact.Core.Results;
using Microsoft.ML;
using TorchSharp;

namespace Maldact.Tests.BackendTests.MLTests.InferenceTests;

/// <summary>
/// Checks that inference and consolidation don't depend on how a stream is split into chunks. Tuning uses larger
/// chunks than the server, so tuned parameters are only valid if both give the same results.
/// </summary>
public class InferenceChunkingTests
{
    private const int Features = 3;
    private const int Classes = 2;

    [Theory]
    [InlineData(ModelSpecification.AlgorithmType.Cnn, ModelSpecification.ResultOverlapTimePoolingMethod.Max, 1)]
    [InlineData(ModelSpecification.AlgorithmType.Cnn, ModelSpecification.ResultOverlapTimePoolingMethod.Average, 64)]
    [InlineData(ModelSpecification.AlgorithmType.Gru, ModelSpecification.ResultOverlapTimePoolingMethod.Max, 64)]
    [InlineData(ModelSpecification.AlgorithmType.Gru, ModelSpecification.ResultOverlapTimePoolingMethod.Average, 7)]
    public void Classify_InSmallChunks_GivesTheSameProbabilitiesAsInOneChunk(
        ModelSpecification.AlgorithmType algorithm, ModelSpecification.ResultOverlapTimePoolingMethod pooling, int chunkSize)
    {
        var specification = new ModelSpecification
        {
            Name = "chunking", Algorithm = algorithm, InputDimension = Features, OutputDimension = Classes,
            WindowSize = 20, WindowStride = 8, OverlapPoolingMethod = pooling,
            Cnn = new CnnParameters { ChannelSizes = [4], KernelSize = 3, Stride = 1 },
            Gru = new GruParameters { HiddenSize = 4, NumLayers = 1, Dropout = 0 }
        };
        TorchModelParameters parameters = CreateRandomParameters(specification);
        var random = new Random(7);
        float[][] frames = Enumerable.Range(0, 300)
            .Select(_ => Enumerable.Range(0, Features).Select(_ => (float)random.NextDouble()).ToArray()).ToArray();

        float[] expected = Classify(parameters, specification, frames, frames.Length);
        float[] actual = Classify(parameters, specification, frames, chunkSize);

        // 36 windows fit into 300 frames, and each completes 8 frames
        expected.Should().HaveCount(36 * 8 * Classes);
        actual.Should().Equal(expected, (a, b) => Math.Abs(a - b) < 1e-5f);
    }

    public static IEnumerable<object[]> Consolidators() =>
    [
        [new BasicConfiguration { FrameRateHz = 100, ClassNames = ["A", "B"], Threshold = 0.5f, HangFrames = 4 }],
        [new SlidingWindowConfiguration
        {
            FrameRateHz = 100, ClassNames = ["A", "B"], WindowDuration = TimeSpan.FromMilliseconds(80),
            ActivationDensity = 0.6f, DeactivationDensity = 0.3f
        }],
        [new ExponentialConfiguration
        {
            FrameRateHz = 100, ClassNames = ["A", "B"], Alpha = 0.2f, ActivationDensity = 0.6f, DeactivationDensity = 0.3f
        }]
    ];

    [Theory]
    [MemberData(nameof(Consolidators))]
    public void Consolidate_InSmallChunks_GivesTheSameEventsAsInOneChunk(ConsolidatorConfiguration configuration)
    {
        // class A is active in frames 100-199 and 400-499, class B in frames 150-299
        var random = new Random(7);
        float[] probabilities = Enumerable.Range(0, 600).SelectMany(t => new[]
        {
            (t is >= 100 and < 200 or >= 400 and < 500 ? 0.8f : 0.1f) + (float)random.NextDouble() * 0.1f,
            (t is >= 150 and < 300 ? 0.8f : 0.1f) + (float)random.NextDouble() * 0.1f
        }).ToArray();

        var expected = Consolidate(configuration, probabilities, 600);

        expected.Select(e => e.Classification.ClassName).Should().BeEquivalentTo("A", "A", "B");
        foreach (int chunkSize in new[] { 1, 7, 64 })
        {
            Consolidate(configuration, probabilities, chunkSize).Should()
                .BeEquivalentTo(expected, options => options.Excluding(e => e.Id).ComparingByMembers<ResultEntry>());
        }
    }

    /// <summary>Downsampling from 1000 to 10 Hz needs 100 frames per output frame, so many chunks of 64 give none.</summary>
    [Theory]
    [InlineData(ModelSpecification.AlgorithmType.Cnn)]
    [InlineData(ModelSpecification.AlgorithmType.Gru)]
    [InlineData(ModelSpecification.AlgorithmType.TreeEnsemble)]
    public async Task ClassifyAsync_ChunksWithoutOutputFrames_GivesTheSameEventsAsInOneChunk(
        ModelSpecification.AlgorithmType algorithm)
    {
        // the signal is high from 3 to 6 s and from 9 to 10 s
        float[][] frames = Enumerable.Range(0, 12000)
            .Select(ms => new[] { ms is >= 3000 and < 6000 or >= 9000 and < 10000 ? 1f : 0f }).ToArray();

        // the models are untrained, so the threshold is set halfway between their outputs
        using var probe = CreateSingleClassEngine(algorithm);
        using var probeChunk = new PipelineChunk(frames, 1);
        CreateDownsamplingPipeline().Process(probeChunk);
        probe.Classify(probeChunk);
        float[] probabilities = probeChunk.CurrentData.ToArray();
        float threshold = (probabilities.Min() + probabilities.Max()) / 2;

        var expected = await DetectAsync(algorithm, threshold, frames, frames.Length);
        var actual = await DetectAsync(algorithm, threshold, frames, 64);

        expected.Should().NotBeEmpty();
        actual.Should().BeEquivalentTo(expected, options => options.Excluding(e => e.Id).ComparingByMembers<ResultEntry>());
    }

    private static async Task<List<ResultEntry>> DetectAsync(
        ModelSpecification.AlgorithmType algorithm, float threshold, float[][] frames, int chunkSize)
    {
        var configuration = new BasicConfiguration { FrameRateHz = 10, ClassNames = ["A"], Threshold = threshold, HangFrames = 1 };
        using var engine = new InferenceEngine(
            CreateSingleClassEngine(algorithm),
            configuration.BuildConsolidator(new StreamTime(TimeSpan.Zero)),
            CreateDownsamplingPipeline());
        var events = new List<ResultEntry>();
        foreach (float[][] part in frames.Chunk(chunkSize))
        {
            using var chunk = new PipelineChunk(part, 1);
            events.AddRange(await engine.ClassifyAsync(chunk));
        }
        return events;
    }

    private static LinearPipelineCompositePreprocessor CreateDownsamplingPipeline() =>
        new([new Resampler(1, sourceRateHz: 1000, targetRateHz: 10, Resampler.AggregationFunction.Mean)]);

    private static IRawInferenceEngine CreateSingleClassEngine(ModelSpecification.AlgorithmType algorithm)
    {
        if (algorithm == ModelSpecification.AlgorithmType.TreeEnsemble)
        {
            // stands in for a trained model: the probability is the mean of the window
            var context = new MLContext();
            var data = context.Data.LoadFromEnumerable(new[] { new TreeDataRow() });
            var model = context.Transforms.CustomMapping<TreeDataRow, TreePrediction>(
                (input, output) => output.Probabilities = [input.Features.Average()], contractName: null).Fit(data);
            return new TreeInferenceEngine(
                context.Model.CreatePredictionEngine<TreeDataRow, TreePrediction>(model),
                seqLength: 4, featureDim: 1, stride: 1, numClasses: 1);
        }

        var specification = new ModelSpecification
        {
            Name = "downsampling", Algorithm = algorithm, InputDimension = 1, OutputDimension = 1,
            WindowSize = 4, WindowStride = 2, OverlapPoolingMethod = ModelSpecification.ResultOverlapTimePoolingMethod.Average,
            Cnn = new CnnParameters { ChannelSizes = [4], KernelSize = 3, Stride = 1 },
            Gru = new GruParameters { HiddenSize = 4, NumLayers = 1, Dropout = 0 }
        };
        return CreateRandomParameters(specification).GetRawInference(specification);
    }

    private static TorchModelParameters CreateRandomParameters(ModelSpecification specification)
    {
        torch.random.manual_seed(1);
        using torch.nn.Module model = specification.Algorithm == ModelSpecification.AlgorithmType.Gru
            ? specification.Gru!.BuildModule("model", specification.InputDimension!.Value, specification.OutputDimension!.Value)
            : specification.Cnn!.BuildModule("model", specification.InputDimension!.Value, specification.OutputDimension!.Value);
        using var stream = new MemoryStream();
        model.save(stream);
        return new TorchModelParameters(stream.ToArray());
    }

    private static float[] Classify(
        TorchModelParameters parameters, ModelSpecification specification, float[][] frames, int chunkSize)
    {
        using var engine = parameters.GetRawInference(specification);
        var output = new List<float>();
        foreach (float[][] part in frames.Chunk(chunkSize))
        {
            using var chunk = new PipelineChunk(part, Features);
            engine.Classify(chunk);
            output.AddRange(chunk.CurrentData.ToArray());
        }
        return output.ToArray();
    }

    private static List<ResultEntry> Consolidate(ConsolidatorConfiguration configuration, float[] probabilities, int chunkSize)
    {
        var consolidator = configuration.BuildConsolidator(new StreamTime(TimeSpan.Zero));
        var events = new List<ResultEntry>();
        foreach (float[] part in probabilities.Chunk(chunkSize * Classes))
        {
            byte[] bytes = new byte[part.Length * sizeof(float)];
            Buffer.BlockCopy(part, 0, bytes, 0, bytes.Length);
            
            using var chunk = PipelineChunk.Rent(part.Length, 1);
            chunk.LoadInferredStateFromBytes(bytes, 0, bytes.Length);
            consolidator.Consolidate(chunk);
            events.AddRange(chunk.YieldFinal());
        }
        return events;
    }
}
