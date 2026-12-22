using FluentAssertions;
using Maldact.Core.ML;
using Maldact.Core.Results;

namespace Maldact.Tests.CoreTests.ResultsTests;

/// <summary>Tests <see cref="ResultEntry"/>.</summary>
public class ResultEntryTests
{
    [Fact]
    public void Constructor_BindsPropertiesCorrectly()
    {
        // arrange
        var targetClass = new ClassificationClass("TestFault");
        var start = new StreamTime("1000");
        var end = new StreamTime("5000");
        var centroid = new StreamTime("3500");
        float score = 0.95f;
        string id = Guid.NewGuid().ToString("N");

        // act
        var entry = new ResultEntry(targetClass, start, end, centroid, score, id);

        // assert
        entry.Classification.Should().Be(targetClass);
        entry.StartTime.Should().Be(start);
        entry.EndTime.Should().Be(end);
        entry.CentroidTime.Should().Be(centroid);
        entry.Score.Should().Be(score);
        entry.Id.Should().Be(id);

        entry.ToString().Should().Contain("TestFault").And.Contain(id);
    }

    [Fact]
    public void ToString_CultureWithDecimalComma_UsesDecimalPoints()
    {
        // arrange
        using var culture = new CultureScope("cs-CZ");
        var entry = new ResultEntry(
            new ClassificationClass("Right"), new StreamTime("4019.5"), new StreamTime("10030"), new StreamTime("7020.25"), 0.95f, "id1");

        // act and assert
        entry.ToString().Should().Be("[S4019.5 ms - E10030 ms | C7020.25 ms] ID id1 SCORE 0.95 RESULT Right");
    }
}