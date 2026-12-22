using System.Net.Sockets;
using FluentAssertions;
using Maldact.CLI.Common;
using Maldact.CLI.Errors;
using Spectre.Console.Testing;

namespace Maldact.Tests.CliTests;

/// <summary>Tests <see cref="ErrorHandler"/>.</summary>
public class ErrorHandlerTests
{
    private readonly TestConsole _out = new();
    private readonly TestConsole _error = new TestConsole().Width(200);

    public static IEnumerable<object[]> Errors() =>
    [
        [new CliException("Network Error", "No route."), "Network Error: No route.\n"],
        [new CliException("Fatal"), "Fatal\n"],
        [CliException.ConnectionLost(new IOException("reset")),
            "Connection Error: Communication with the remote server was lost.\nError details: reset\n"],
        [new FormatException("Bad time."), "Error: Bad time.\n"],
        [new InvalidDataException("No configuration."), "Error: No configuration.\n"],
        [new FileNotFoundException("No file."), "Error: No file.\n"],
        [new SocketException((int)SocketError.TimedOut), "Unexpected Error\nError details: SocketException: "],
        [new InvalidOperationException("Failed for [a.json]: [/] [red]"),
            "Unexpected Error\nError details: InvalidOperationException: Failed for [a.json]: [/] [red]\n"],
        [new CliException("[Title]", "[bold]", "[/]"), "[Title]: [bold]\nError details: [/]\n"]
    ];

    [Theory]
    [MemberData(nameof(Errors))]
    public void Handle_PrintsMessageToStandardErrorAndReturnsOne(Exception exception, string expected)
    {
        // arrange
        var handler = new ErrorHandler(new Terminal { Out = _out, Error = _error });

        // act
        int exitCode = handler.Handle(exception);

        // assert
        exitCode.Should().Be(1);
        _error.Output.Should().StartWith(expected);
        _out.Output.Should().BeEmpty();
    }
}
