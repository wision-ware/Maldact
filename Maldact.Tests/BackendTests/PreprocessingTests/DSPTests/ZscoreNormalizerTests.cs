using FluentAssertions;
using Maldact.Backend.Preprocessing.DSPs;
using Maldact.Core.Data;

namespace Maldact.Tests.BackendTests.PreprocessingTests.DSPTests;

public class ZScoreNormalizerTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    public void Constructor_WrongNumberOfValues_ThrowsArgumentException(int meanCount, int stdDevCount)
    {
        Action act = () => new ZScoreNormalizer(dimension: 2, new float[meanCount], new float[stdDevCount]);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Process_EmptyChunk_ReturnsEmptyArray()
    {
        var sut = new ZScoreNormalizer(dimension: 1, new[] { 0f }, new[] { 1f });
        using var chunk = new PipelineChunk(Array.Empty<float[]>(), 1);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().BeEmpty();
    }

    [Fact]
    public void Process_ZeroVariance_SafelyReturnsZeroes()
    {
        var sut = new ZScoreNormalizer(dimension: 1, new[] { 42f }, new[] { 0f });
        var input = new[] { new[] { 42f }, new[] { 42f }, new[] { 50f } };
        using var chunk = new PipelineChunk(input, 1);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().Equal(0f, 0f, 0f);
    }

    [Fact]
    public void Process_GlobalStats_UsesProvidedValues()
    {
        var sut = new ZScoreNormalizer(dimension: 1, globalMeans: new[] { 10f }, globalStdDevs: new[] { 2f });
        var input = new[] { new[] { 8f }, new[] { 10f }, new[] { 14f } };
        using var chunk = new PipelineChunk(input, 1);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().Equal(-1f, 0f, 2f);
    }

    [Fact]
    public void Process_MultipleDimensions_ScalesIndependently()
    {
        var sut = new ZScoreNormalizer(dimension: 2, globalMeans: new[] { 5f, 20f }, globalStdDevs: new[] { 5f, 10f });
        var input = new[] { new[] { 0f, 10f }, new[] { 10f, 30f } };
        using var chunk = new PipelineChunk(input, 2);

        sut.Process(chunk);

        chunk.CurrentData.ToArray().Should().Equal(-1f, -1f, 1f, 1f);
    }
}