using System.Runtime.Serialization.DataContracts;
using FluentAssertions;
using Maldact.Backend.ML.Builders;
using Maldact.Backend.ML.ModelParameters;
using Maldact.Backend.ML.Packaging;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Training;
using Maldact.Core.Results;

namespace Maldact.Tests.BackendTests.MLTests.BuildersTests;

/// <summary>Tests <see cref="InferenceEngineFactory"/>.</summary>
public class InferenceEngineFactoryTests
{
    /// <summary>
    /// Covers artifacts with <see langword="null"/> in required properties, which deserialization can produce.
    /// </summary>
    [Fact]
    public void Constructor_NullOrInvalidArtifact_ThrowsArgumentExceptions()
    {
        // act & assert
        FluentActions.Invoking(() => new InferenceEngineFactory(null!))
            .Should().Throw<ArgumentNullException>();

        // not created with CreateBaseArtifact, because it replaces null with a default
        FluentActions.Invoking(() => new InferenceEngineFactory(new DeploymentArtifact
        {
            Specification = null!,
            Contract = CreateValidContract(),
            Parameters = new TorchModelParameters(Array.Empty<byte>()),
            ConsolidatorConfiguration = new DummyConfiguration {ClassNames = [], FrameRateHz = 10}
        })).Should().Throw<ArgumentException>().WithMessage("*Model Specification*");

        FluentActions.Invoking(() => new InferenceEngineFactory(new DeploymentArtifact
        {
            Specification = CreateValidSpec(ModelSpecification.AlgorithmType.Gru),
            Contract = null!,
            Parameters = new TorchModelParameters(Array.Empty<byte>()),
            ConsolidatorConfiguration = new DummyConfiguration {ClassNames = [], FrameRateHz = 10}
        })).Should().Throw<ArgumentException>().WithMessage("*Data Contract*");
    }

    [Fact]
    public void Constructor_NormalizationValuesAreMissing_AsksToTrainAgain()
    {
        var normalization = new PreprocessingStep
        {
            Type = PreprocessingStep.PreprocessingStepType.Normalization,
            Normalization = new NormalizationOptions { Method = NormalizationOptions.NormalizationMethod.ZScore, Mean = 1 }
        };

        FluentActions.Invoking(() => new InferenceEngineFactory(new DeploymentArtifact
        {
            Specification = CreateValidSpec(ModelSpecification.AlgorithmType.Gru),
            Contract = CreateValidContract() with { Pipeline = [normalization] },
            Parameters = new TorchModelParameters(Array.Empty<byte>()),
            ConsolidatorConfiguration = new DummyConfiguration {ClassNames = [], FrameRateHz = 10}
        })).Should().Throw<ArgumentException>().WithMessage("*normalized*model train*");
    }

    [Fact]
    public void Constructor_TreeEnsembleWithMismatchedParameters_ThrowsInvalidOperationException()
    {
        // arrange
        var artifact = CreateBaseArtifact(
            spec: CreateValidSpec(ModelSpecification.AlgorithmType.TreeEnsemble),
            parameters: new TorchModelParameters(Array.Empty<byte>()) // a tree model needs TreeModelParameters
        );

        // act & assert
        FluentActions.Invoking(() => new InferenceEngineFactory(artifact))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*do not match the TreeEnsemble*");
    }

    [Fact]
    public void Constructor_TreeEnsembleWithEmptyBytes_ThrowsInvalidOperationException()
    {
        // arrange
        var artifact = CreateBaseArtifact(
            spec: CreateValidSpec(ModelSpecification.AlgorithmType.TreeEnsemble),
            parameters: new TreeModelParameters(Array.Empty<byte>())
        );

        // act & assert
        FluentActions.Invoking(() => new InferenceEngineFactory(artifact))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*byte payload is empty*");
    }

    [Fact]
    public void Create_TorchAlgorithmWithMismatchedParameters_ThrowsInvalidOperationException()
    {
        // arrange
        var artifact = CreateBaseArtifact(
            spec: CreateValidSpec(ModelSpecification.AlgorithmType.Cnn),
            parameters: new TreeModelParameters(new byte[] { 0x01, 0x02 }) // Mismatch!
        );
        
        var sut = new InferenceEngineFactory(artifact);

        // act & assert
        FluentActions.Invoking(() => sut.Create(new StreamTime(TimeSpan.Zero)))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*do not match Torch algorithm types*");
    }

    [Fact]
    public void Create_UnsupportedAlgorithm_ThrowsNotSupportedException()
    {
        // arrange
        var artifact = CreateBaseArtifact(
            spec: CreateValidSpec((ModelSpecification.AlgorithmType)999),
            parameters: new TorchModelParameters(new byte[] { 0x01 })
        );
        
        var sut = new InferenceEngineFactory(artifact);

        // act & assert
        FluentActions.Invoking(() => sut.Create(new StreamTime(TimeSpan.Zero)))
            .Should().Throw<NotSupportedException>()
            .WithMessage("*is not supported for inference*");
    }

    // --- SETUP HELPERS ---

    private static ModelSpecification CreateValidSpec(ModelSpecification.AlgorithmType algo) => new()
    {
        Name = "UnitTestModel",
        Algorithm = algo,
        InputDimension = 10,
        OutputDimension = 2,
        WindowSize = 32,
        WindowStride = 16,
        OverlapPoolingMethod = ModelSpecification.ResultOverlapTimePoolingMethod.Max
    };

    private static PreprocessingContract CreateValidContract() => new()
    {
        Pipeline = new List<PreprocessingStep>(),
        FinalReshaping = new ReshapingOptions { Method = ReshapingOptions.ReshapeMethod.Strict, TargetDimension = 10 },
        InputDimension = 10,
        InputSampleRate = 100.0
    };

    /// <summary>Creates a minimal artifact. Arguments left out get a valid default.</summary>
    private static DeploymentArtifact CreateBaseArtifact(
        ModelSpecification? spec = null, 
        PreprocessingContract? contract = null, 
        IModelParameters? parameters = null) 
    {
        return new DeploymentArtifact
        {
            Specification = spec ?? CreateValidSpec(ModelSpecification.AlgorithmType.Gru),
            Contract = contract ?? CreateValidContract(),
            Parameters = parameters ?? new TorchModelParameters(new byte[] { 0x00 }),
            ConsolidatorConfiguration = new DummyConfiguration()
            {
                ClassNames = [],
                FrameRateHz = 10
            }
        };
    }

    // required, but not used by the factory
    private record class DummyConfiguration : ConsolidatorConfiguration
    {
        public IResultConsolidator BuildConsolidator(StreamTime sessionStartTime) 
            => throw new NotImplementedException();
    }
}