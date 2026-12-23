namespace Maldact.CLI.Common;

/// <summary>Opens files on disk and the standard input of the process.</summary>
public sealed class StreamInputSource : IStreamInputSource
{
    /// <inheritdoc />
    public StreamInput Open(string? filePath) => filePath != null
        ? new StreamInput(File.OpenRead(filePath), $"file '{filePath}'")
        : new StreamInput(Console.OpenStandardInput(), "stdin");
}
