namespace Maldact.CLI.Common;

/// <summary>
/// Handles each report before the reporting code continues. <see cref="Progress{T}"/> instead queues them, so they
/// can arrive late or out of order.
/// </summary>
/// <param name="handler">Called for each report.</param>
internal sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
{
    /// <inheritdoc />
    public void Report(T value) => handler(value);
}
