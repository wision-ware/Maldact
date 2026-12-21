using System.Text.Json.Serialization;

namespace Maldact.Core.ML.Consolidation.Tuning;

/// <summary>Parameters of a consolidator, as stored in the deployment artifact.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$strategy")]
[JsonDerivedType(typeof(BasicConfiguration), "basic_attention")]
[JsonDerivedType(typeof(SlidingWindowConfiguration), "sliding_window_hysteresis")]
[JsonDerivedType(typeof(ExponentialConfiguration), "exponential_hysteresis")]
public abstract record ConsolidatorConfiguration
{
    /// <summary>Rate of the prediction frames, in Hz.</summary>
    public required double FrameRateHz { get; init; }

    /// <summary>Class labels, in the order of the model's outputs.</summary>
    public required string[] ClassNames  { get; init; }
}

/// <summary>Parameters of the threshold consolidator.</summary>
public record BasicConfiguration : ConsolidatorConfiguration
{
    /// <summary>Probability at or above which a frame counts as part of an event.</summary>
    public required float Threshold { get; init; }

    /// <summary>Number of consecutive frames below the threshold after which an event ends.</summary>
    public required int HangFrames { get; init; }
}

/// <summary>Parameters shared by consolidators that open and close events at different thresholds.</summary>
public abstract record HysteresisConfiguration : ConsolidatorConfiguration
{
    /// <summary>Average probability over the window at which an event starts.</summary>
    public required float ActivationDensity { get; init; }

    /// <summary>Average probability over the window at which an event ends.</summary>
    public required float DeactivationDensity { get; init; }
}

/// <summary>Parameters of the sliding-window consolidator.</summary>
public record SlidingWindowConfiguration : HysteresisConfiguration
{
    /// <summary>Length of the averaging window.</summary>
    public required TimeSpan WindowDuration { get; init; }
}

/// <summary>Parameters of the exponential moving average consolidator.</summary>
public record ExponentialConfiguration : HysteresisConfiguration
{
    /// <summary>Weight of the newest frame, from 0 to 1. Higher values react faster.</summary>
    public required float Alpha { get; init; } 
}