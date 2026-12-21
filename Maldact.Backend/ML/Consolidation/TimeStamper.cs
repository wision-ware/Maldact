using Maldact.Core.Results;

namespace Maldact.Backend.ML.Consolidation;

/// <summary>Converts frame indices to stream times.</summary>
public class TimeStamper
{
    private readonly double _frameRateHz;
    private readonly StreamTime _t0;

    /// <summary>Creates a converter for one stream.</summary>
    /// <param name="frameRateHz">Rate of the frames, in Hz.</param>
    /// <param name="t0">Time of frame 0.</param>
    public TimeStamper(double frameRateHz, StreamTime t0)
    {
        _frameRateHz = frameRateHz;
        _t0 = t0;
    }

    /// <summary>Gets the time of a frame.</summary>
    /// <param name="sampleIndex">Index of the frame, starting from 0.</param>
    public StreamTime GetTime(long sampleIndex)
    {
        var offset = TimeSpan.FromSeconds(sampleIndex / _frameRateHz);

        return _t0 + offset;
    }
    
    /// <summary>Gets the time of a position between frames.</summary>
    /// <param name="sampleIndex">Fractional frame index, starting from 0.</param>
    public StreamTime GetTime(double sampleIndex)
    {
        var offset = TimeSpan.FromSeconds(sampleIndex / _frameRateHz);

        return _t0 + offset;
    }
}