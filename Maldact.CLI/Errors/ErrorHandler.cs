using Maldact.CLI.Common;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Maldact.CLI.Errors;

/// <summary>Shows the exceptions that end a command and chooses the exit code.</summary>
public sealed class ErrorHandler(ITerminal terminal)
{
    /// <summary>Exit code of every failed command.</summary>
    public const int FailureExitCode = 1;

    /// <summary>Prints a message to standard error.</summary>
    /// <param name="exception">The exception that ended the command.</param>
    /// <returns>The exit code.</returns>
    public int Handle(Exception exception)
    {
        CliException error = exception switch
        {
            CliException expected => expected,

            // the messages of these are meant for users
            CommandAppException or FormatException or InvalidDataException
                or FileNotFoundException or DirectoryNotFoundException => new CliException("Error", exception.Message),

            _ => new CliException("Unexpected Error", details: $"{exception.GetType().Name}: {exception.Message}")
        };

        string title = Markup.Escape(error.Title);
        terminal.Error.MarkupLine(error.Description is null
            ? $"[bold red]{title}[/]"
            : $"[bold red]{title}:[/] {Markup.Escape(error.Description)}");

        if (error.Details is not null)
        {
            terminal.Error.MarkupLine($"[red]Error details:[/] {Markup.Escape(error.Details)}");
        }

        return FailureExitCode;
    }
}
