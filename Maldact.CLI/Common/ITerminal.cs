using Spectre.Console;

namespace Maldact.CLI.Common;

/// <summary>The consoles that commands write to.</summary>
public interface ITerminal
{
    /// <summary>Standard output, for results.</summary>
    IAnsiConsole Out { get; }

    /// <summary>Standard error, for progress and error messages.</summary>
    IAnsiConsole Error { get; }

    /// <summary>Writes a line to standard output exactly as given, for output that scripts read.</summary>
    /// <remarks>
    /// <see cref="Out"/> wraps text to the width of the terminal, which is a guess when the output is piped.
    /// </remarks>
    /// <param name="text">The text to write.</param>
    void WriteRaw(string text);
}
