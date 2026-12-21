using Maldact.CLI.Common;
using Maldact.Core.ML;
using Maldact.Core.Results;
using Spectre.Console.Cli;

namespace Maldact.CLI.Commands.Results;

/// <summary>Shared options of the commands that select results by time and class.</summary>
public class QuerySettings : GlobalCommandSettings
{
    /// <summary>Earliest start time of an event, inclusive.</summary>
    [CommandOption("-m|--min|--min-timestamp <minimumTime>")]
    public string? MinimumTime { get; init; }
    
    /// <summary>Latest start time of an event, inclusive.</summary>
    [CommandOption("-x|--max|--max-timestamp <maximumTime>")]
    public string? MaximumTime { get; init; }
    
    /// <summary>Classes to include. All classes are included if none are given.</summary>
    [CommandOption("-f|--filter|--filter-classes <classNames>")]
    public string[]? FilteredClasses { get; init; }
    
    /// <summary>The options as a query.</summary>
    /// <exception cref="ArgumentException">A time can't be parsed.</exception>
    public ResultQuery Query => new()
    {
        MinTime = MinimumTime != null ? new StreamTime(MinimumTime) : null,
        MaxTime = MaximumTime != null ? new StreamTime(MaximumTime) : null,
        Classes = FilteredClasses != null 
            ? new HashSet<ClassificationClass>(FilteredClasses.Select(c => new ClassificationClass(c))) 
            : null
    };
}