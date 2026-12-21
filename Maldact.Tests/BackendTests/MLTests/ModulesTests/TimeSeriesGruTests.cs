using FluentAssertions;
using Maldact.Backend.ML.Modules;
using TorchSharp;

namespace Maldact.Tests.BackendTests.MLTests.ModulesTests;

/// <summary>Tests <see cref="TimeSeriesGru"/>.</summary>
public class TimeSeriesGruTests
{
    [Theory]
    [InlineData(0, 32, 2)]
    [InlineData(10, -1, 2)]
    [InlineData(10, 32, 0)]
    public void Constructor_InvalidDimensions_ThrowsArgumentOutOfRangeException(
        int inputDim, int hiddenSize, int numClasses)
    {
        // arrange & act
        Action act = () => new TimeSeriesGru(
            name: "test_gru",
            inputDimension: inputDim,
            hiddenSize: hiddenSize,
            numLayers: 1,
            numClasses: numClasses,
            dropout: 0.0);

        // assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Forward_ValidInput_ReturnsCorrectlyShapedTargetTensor()
    {
        // arrange
        int batchSize = 4;
        int inputFeatures = 6;
        int sequenceLength = 50;
        int hiddenSize = 32;
        int numClasses = 3;

        using var sut = new TimeSeriesGru(
            name: "test_gru",
            inputDimension: inputFeatures,
            hiddenSize: hiddenSize,
            numLayers: 2,
            numClasses: numClasses,
            dropout: 0.1);

        // same layout as GruLabeledBatchFormatter: [batch, timesteps, features]
        using var dummyInput = torch.randn(batchSize, sequenceLength, inputFeatures);

        // act
        using var output = sut.forward(dummyInput);

        // assert
        output.Should().NotBeNull();
        
        // [batch, timesteps, classes]
        output.shape.Should().BeEquivalentTo(
            new long[] { batchSize, sequenceLength, numClasses }, 
            options => options.WithStrictOrdering());
        
        // training needs gradients
        output.requires_grad.Should().BeTrue();
    }
}