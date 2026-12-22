using Spectre.Console;

namespace Maldact.CLI.Common;

/// <summary>The consoles that commands write to. Replaceable in tests.</summary>
public static class Terminal
{
    /// <summary>Standard output, for results.</summary>
    public static IAnsiConsole Out { get; set; } = AnsiConsole.Console;

    /// <summary>Standard error, for progress and error messages.</summary>
    public static IAnsiConsole Error { get; set; } = AnsiConsole.Create(new AnsiConsoleSettings
    {
        Out = new AnsiConsoleOutput(Console.Error)
    });

    /// <summary>Writes a line to standard output exactly as given, for output that scripts read.</summary>
    /// <remarks>
    /// <see cref="Out"/> wraps text to the width of the terminal, which is a guess when the output is piped.
    /// </remarks>
    /// <param name="text">The text to write.</param>
    public static void WriteRaw(string text) => Out.Profile.Out.Writer.WriteLine(text);
}