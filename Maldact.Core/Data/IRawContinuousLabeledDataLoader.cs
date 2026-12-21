using Maldact.Core.ML.Training;

namespace Maldact.Core.Data;

/// <summary>Supplies the validation data as one continuous recording. Used to tune consolidators.</summary>
public interface IRawContinuousLabeledDataLoader
{
    /// <summary>Reads the validation streams one after another, in consecutive chunks of varying length.</summary>
    /// <returns>Chunks indexed as [timestep][feature].</returns>
    IEnumerable<float[][]> GetContinuousWindows();
    
    /// <summary>
    /// Gets the labeled events of all validation streams, with offsets shifted as if the streams were joined end to
    /// end.
    /// </summary>
    AbsoluteEvent[] GetGroundTruthEvents();
}