namespace Maldact.Core.Config.ConfigDefinitions;

using System.ComponentModel.DataAnnotations;

/// <summary>Settings of a server instance: its identity, access keys, and result retention.</summary>
public record ServerConfiguration
{
    /// <summary>Name that identifies this server.</summary>
    [Required(AllowEmptyStrings = false, ErrorMessage = "ServerId is required to uniquely identify this node.")]
    public string ServerId { get; init; } = string.Empty;
    
    /// <summary>
    /// Keys with full access, including stopping the server. A key must not also appear in <see cref="UserKeys"/>.
    /// </summary>
    [Required]
    public HashSet<string> AdminKeys { get; init; } = new();

    /// <summary>Keys that can stream data and manage their own results.</summary>
    [Required]
    public HashSet<string> UserKeys { get; init; } = new();
    
    /// <summary>Maximum number of results to keep in memory. Not enforced yet.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Backlog count must be a valid positive number.")]
    public int? MaxResultBacklogCount { get; init; } = 10000;

    /// <summary>Maximum age of a result in minutes. Not enforced yet.</summary>
    [Range(1, int.MaxValue)]
    public int? MaxResultRetentionMinutes { get; init; } = 60;
}