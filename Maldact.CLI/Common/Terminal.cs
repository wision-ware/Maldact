using Spectre.Console;

namespace Maldact.CLI.Common;

/// <summary>Writes to the console of the process. The consoles are replaceable in tests.</summary>
public sealed class Terminal : ITerminal
{
    /// <inheritdoc />
    public IAnsiConsole Out { get; set; } = AnsiConsole.Console;

    /// <inheritdoc />
    public IAnsiConsole Error { get; set; } = AnsiConsole.Create(new AnsiConsoleSettings
    {
        Out = new AnsiConsoleOutput(Console.Error)
    });

    /// <inheritdoc />
    public void WriteRaw(string text) => Out.Profile.Out.Writer.WriteLine(text);
}
