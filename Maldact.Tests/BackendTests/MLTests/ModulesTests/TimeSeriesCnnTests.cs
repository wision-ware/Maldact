using FluentAssertions;
using Maldact.Backend.ML.Modules;
using TorchSharp;

namespace Maldact.Tests.BackendTests.MLTests.ModulesTests;

/// <summary>Tests <see cref="TimeSeriesCnn"/>.</summary>
public class TimeSeriesCnnTests
{
    [Fact]
    public void Constructor_NullChannelSizes_ThrowsArgumentNullException()
    {
        // arrange & act
        Action act = () => new TimeSeriesCnn(
            name: "test_cnn",
            inputChannels: 3,
            channelSizes: null!,
            kernelSize: 3,
            numClasses: 2);

        // assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_EmptyChannelSizes_ThrowsArgumentException()
    {
        // arrange & act
        Action act = () => new TimeSeriesCnn(
            name: "test_cnn",
            inputChannels: 3,
            channelSizes: Array.Empty<int>(),
            kernelSize: 3,
            numClasses: 2);

        // assert
        act.Should().Throw<ArgumentException>().WithMessage("*at least one hidden layer*");
    }

    [Fact]
    public void Forward_ValidInput_ReturnsCorrectlyPermutedTargetShape()
    {
        // arrange
        int batchSize = 4;
        int inputFeatures = 6;
        int sequenceLength = 50;
        int numClasses = 3;

        using var sut = new TimeSeriesCnn(
            name: "test_cnn",
            inputChannels: inputFeatures,
            channelSizes: new[] { 16, 32 },
            kernelSize: 5,
            numClasses: numClasses);

        // same layout as CnnLabeledBatchFormatter: [batch, timesteps, features]
        using var dummyInput = torch.randn(batchSize, sequenceLength, inputFeatures);

        // act
        using var output = sut.forward(dummyInput);

        // assert
        output.Should().NotBeNull();
        
        // [batch, timesteps, classes]
        output.shape.Should().BeEquivalentTo(new long[] { batchSize, sequenceLength, numClasses }, options => options.WithStrictOrdering());
        
        // training needs gradients
        output.requires_grad.Should().BeTrue();
    }
}