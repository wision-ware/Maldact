using Maldact.Client.Indexing;

namespace Maldact.CLI.Rendering;

/// <summary>Names the kinds of configuration files.</summary>
internal static class ConfigurationKindExtensions
{
    /// <summary>Gets the name shown to users.</summary>
    /// <param name="kind">The kind of configuration.</param>
    public static string GetLabel(this ConfigurationKind kind) => kind switch
    {
        ConfigurationKind.Server => "Server Configuration",
        ConfigurationKind.Preprocessing => "Preprocessing Contract",
        ConfigurationKind.Training => "Training Configuration",
        ConfigurationKind.Model => "Model Specification",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
