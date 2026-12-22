using System.Text;
using FluentAssertions;
using Maldact.Client.Networking.ServerCommands;
using Maldact.Core.Results;

namespace Maldact.Tests.ClientTests.NetworkingTests;

/// <summary>Tests <see cref="ResultsServerCommand"/>.</summary>
public class ResultsServerCommandTests
{
    [Fact]
    public void QueryCommand_CultureWithDecimalComma_SendsDecimalPoints()
    {
        // arrange
        using var culture = new CultureScope("cs-CZ");
        var query = new ResultQuery { MinTime = new StreamTime("1500.5"), MaxTime = new StreamTime("2500.25") };

        // act
        var text = Encoding.UTF8.GetString(new ResultsQueryServerCommand(query).GetBytes());

        // assert
        text.Should().Contain("--min 1500.5 ").And.Contain("--max 2500.25 ");
    }
}
