using System.Text.Json;
using Maldact.Core.Config.ConfigDefinitions;
using Maldact.Core.ML.Consolidation;
using Maldact.Core.ML.Consolidation.Tuning;
using Maldact.Core.ML.Training;

namespace Maldact.Backend.ML.Packaging;

/// <summary>A trained model with everything needed to run it on a server.</summary>
public record DeploymentArtifact
{
    /// <summary>The model's architecture and windowing.</summary>
    public required ModelSpecification Specification { get; init; }

    /// <summary>The preprocessing that the model was trained with.</summary>
    public required PreprocessingContract Contract { get; init; }

    /// <summary>The trained parameters.</summary>
    public required IModelParameters Parameters { get; init; }

    /// <summary>The consolidator found by tuning.</summary>
    public required ConsolidatorConfiguration ConsolidatorConfiguration { get; init; }
}