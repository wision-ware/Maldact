namespace Maldact.CLI.Errors;

/// <summary>An expected error, shown to the user without the exception's type.</summary>
/// <param name="title">Kind of the error, such as <c>Network Error</c>.</param>
/// <param name="message">What went wrong, or <see langword="null"/> if the title says it.</param>
/// <param name="details">Additional information for a second line, usually from another exception.</param>
public sealed class CliException(string title, string? message = null, string? details = null)
    : Exception(message ?? title)
{
    /// <summary>Kind of the error.</summary>
    public string Title { get; } = title;

    /// <summary>What went wrong, or <see langword="null"/> if the title says it.</summary>
    public string? Description { get; } = message;

    /// <summary>Additional information, or <see langword="null"/> if there is none.</summary>
    public string? Details { get; } = details;

    /// <summary>Creates the error for a failed exchange with the server.</summary>
    /// <param name="cause">The exception that ended it.</param>
    public static CliException ConnectionLost(Exception cause) =>
        new("Connection Error", "Communication with the remote server was lost.", cause.Message);
}
