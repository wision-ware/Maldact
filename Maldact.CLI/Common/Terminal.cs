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
}