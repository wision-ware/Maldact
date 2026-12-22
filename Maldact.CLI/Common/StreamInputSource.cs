namespace Maldact.CLI.Common;

/// <summary>Opens files on disk and the standard input of the process.</summary>
public sealed class StreamInputSource : IStreamInputSource
{
    /// <inheritdoc />
    public Stream Open(string? filePath) => filePath != null
        ? File.OpenRead(filePath)
        : Console.OpenStandardInput();
}
