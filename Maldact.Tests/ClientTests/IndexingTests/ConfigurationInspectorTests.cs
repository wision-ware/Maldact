using FluentAssertions;
using Maldact.Client.Indexing;
using Maldact.Core.Config.ConfigDefinitions;
using Moq;

namespace Maldact.Tests.ClientTests.IndexingTests;

/// <summary>Tests <see cref="ConfigurationInspector"/>.</summary>
public class ConfigurationInspectorTests
{
    private readonly Mock<IConfigurationIndexManager> _indexManager = new();

    [Fact]
    public void Inspect_NoIndex_ReturnsNull() =>
        new ConfigurationInspector(_indexManager.Object).Inspect().Should().BeNull();

    [Fact]
    public void Inspect_ReportsTheStateOfEveryKind()
    {
        // arrange
        string existing = typeof(ConfigurationInspectorTests).Assembly.Location;
        _indexManager.Setup(m => m.GetCurrentState()).Returns(new ConfigurationIndex(null, null, null, null)
        {
            PreprocessingContractPath = "missing.json", TrainingConfigurationPath = existing, ModelSpecificationPath = existing
        });
        _indexManager.Setup(m => m.Verify<ModelSpecification>(existing)).Returns(true);

        // act
        var reports = new ConfigurationInspector(_indexManager.Object).Inspect();

        // assert
        reports.Should().Equal(
            new ConfigurationFileReport(ConfigurationKind.Server, null, ConfigurationFileState.Unset),
            new ConfigurationFileReport(ConfigurationKind.Preprocessing, "missing.json", ConfigurationFileState.NotFound),
            new ConfigurationFileReport(ConfigurationKind.Training, existing, ConfigurationFileState.Invalid),
            new ConfigurationFileReport(ConfigurationKind.Model, existing, ConfigurationFileState.Valid));
    }
}
