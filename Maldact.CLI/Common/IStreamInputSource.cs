namespace Maldact.CLI.Common;

/// <summary>Opens the data that the <c>stream</c> command sends.</summary>
public interface IStreamInputSource
{
    /// <summary>Opens a file or standard input.</summary>
    /// <param name="filePath">The file to open, or <see langword="null"/> for standard input.</param>
    /// <returns>The opened input. The caller must dispose it.</returns>
    StreamInput Open(string? filePath);
}
