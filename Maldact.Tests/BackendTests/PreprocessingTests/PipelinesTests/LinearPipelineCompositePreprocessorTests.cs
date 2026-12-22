using FluentAssertions;
using Maldact.Backend.Preprocessing.DSPs;
using Maldact.Backend.Preprocessing.Pipelines;
using Maldact.Core.Data;
using Maldact.Core.Preprocessing;

namespace Maldact.Tests.BackendTests.PreprocessingTests.PipelinesTests;

/// <summary>Tests <see cref="LinearPipelineCompositePreprocessor"/>.</summary>
public class LinearPipelineCompositePreprocessorTests
{
    [Fact]
    public void Constructor_NullOrEmptySteps_ThrowsArgumentException()
    {
        FluentActions.Invoking(() => new LinearPipelineCompositePreprocessor(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new LinearPipelineCompositePreprocessor([])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_DimensionsOfNeighborsDiffer_ThrowsInvalidOperationException()
    {
        IDataPreprocessor[] steps = [Add(1, dimension: 2), Add(1, dimension: 3)];

        FluentActions.Invoking(() => new LinearPipelineCompositePreprocessor(steps))
            .Should().Throw<InvalidOperationException>().WithMessage("*2*3*");
    }

    [Fact]
    public void Constructor_ValidSteps_TakesDimensionsFromFirstAndLastStep()
    {
        var sut = new LinearPipelineCompositePreprocessor([Add(1, dimension: 2), new Reshaper(2, 5, Reshaper.ReshapeMethod.TruncateOrZeroFill)]);

        sut.InputDimension.Should().Be(2);
        sut.OutputDimension.Should().Be(5);
    }

    [Fact]
    public void Process_SeveralSteps_RunsThemInOrder()
    {
        var sut = new LinearPipelineCompositePreprocessor([Add(1, dimension: 1), Multiply(10), Add(3, dimension: 1)]);
        using var chunk = new PipelineChunk([[0f], [2f]], 1);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().Equal(13f, 33f);
    }

    [Fact]
    public void Process_EmptyChunk_StaysEmpty()
    {
        var sut = new LinearPipelineCompositePreprocessor([Add(1, dimension: 1)]);
        using var chunk = new PipelineChunk(Array.Empty<float[]>(), 1);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().BeEmpty();
    }

    private static Rescaler Add(float amount, int dimension) => new(dimension, frame =>
    {
        for (int i = 0; i < frame.Length; i++) frame[i] += amount;
    });

    private static Rescaler Multiply(float factor) => new(1, frame =>
    {
        for (int i = 0; i < frame.Length; i++) frame[i] *= factor;
    });
}
