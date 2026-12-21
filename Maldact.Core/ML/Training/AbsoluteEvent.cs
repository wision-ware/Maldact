namespace Maldact.Core.ML.Training;

/// <summary>A labeled event in a recording.</summary>
public record AbsoluteEvent
{
    /// <summary>Unique ID, generated when the event is created.</summary>
    public string Id { get; } = Guid.NewGuid().ToString();

    /// <summary>The class of the event.</summary>
    public required ClassificationClass Class { get; init; }
    
    /// <summary>Start of the event, relative to the start of the recording.</summary>
    public required TimeSpan StartOffset { get; init; }
    
    /// <summary>End of the event, relative to the start of the recording.</summary>
    public required TimeSpan EndOffset { get; init; }
    
    /// <summary>Length of the event.</summary>
    public TimeSpan Duration => EndOffset - StartOffset;
}