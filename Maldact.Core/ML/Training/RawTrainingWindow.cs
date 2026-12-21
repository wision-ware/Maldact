namespace Maldact.Core.ML.Training;

/// <summary>A window of a recording and the labeled events that overlap it.</summary>
public record RawTrainingWindow
{
    /// <summary>The data, indexed as [timestep][feature].</summary>
    public float[][] Features { get; init; }
    
    /// <summary>
    /// The events that overlap the window. Their offsets are relative to the recording, not the window.
    /// </summary>
    public IReadOnlyList<AbsoluteEvent> GroundTruthEvents { get; init; }
    
    /// <summary>Start of the window, relative to the start of the recording.</summary>
    public TimeSpan StartOffset { get; init; }
    
    /// <summary>End of the window, relative to the start of the recording.</summary>
    public TimeSpan EndOffset { get; init; }

    /// <summary>Length of the window.</summary>
    public TimeSpan Duration => EndOffset - StartOffset;

    /// <summary>Creates a window.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="endOffset"/> is before <paramref name="startOffset"/>.
    /// </exception>
    public RawTrainingWindow(
        float[][] features, 
        IReadOnlyList<AbsoluteEvent> groundTruthEvents, 
        TimeSpan startOffset, 
        TimeSpan endOffset)
    {
        if (endOffset < startOffset) 
            throw new ArgumentException("EndOffset cannot be earlier than StartOffset.");

        Features = features;
        GroundTruthEvents = groundTruthEvents;
        StartOffset = startOffset;
        EndOffset = endOffset;
    }
}