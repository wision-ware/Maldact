using System.Globalization;
using Maldact.Core.ML;

namespace Maldact.Core.Results;

/// <summary>An event detected in a data stream.</summary>
/// <param name="Classification">The class of the event.</param>
/// <param name="StartTime">Start of the event.</param>
/// <param name="EndTime">End of the event.</param>
/// <param name="CentroidTime">Mean time of the event's frames, weighted by their probabilities.</param>
/// <param name="Score">Mean probability over the event.</param>
/// <param name="Id">Unique ID of the event.</param>
public sealed record ResultEntry(
    ClassificationClass Classification,
    StreamTime StartTime,
    StreamTime EndTime,
    StreamTime CentroidTime,
    float Score,
    string Id
)
{
    /// <summary>Rough size of one entry in memory, used for the server's memory estimate.</summary>
    public const int EstimatedBytesAllocated = 96;
    
    /// <summary>Formats the event the same way in every culture, because clients and scripts read it.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"[S{StartTime} - E{EndTime} | C{CentroidTime}] ID {Id} SCORE {Score} RESULT {Classification}");
}