using System.Text;
using Maldact.Core.ML;
using Maldact.Core.Results;

namespace Maldact.Client.Networking.ServerCommands;

/// <summary>Base class for the <c>results</c> commands.</summary>
/// <param name="commandText">The command, without the leading <c>results</c>.</param>
public abstract class ResultsServerCommand(string commandText) : ServerCommand($"results {commandText}");

/// <summary>Requests the result with the latest start time.</summary>
public sealed class ResultsLatestServerCommand() : ResultsServerCommand("latest");

/// <summary>Requests all results. The server does not implement this command yet and responds with an error.</summary>
public sealed class ResultsListServerCommand() : ResultsServerCommand("list");

/// <summary>Requests results by ID.</summary>
/// <param name="resultIds">IDs of the results.</param>
public sealed class ResultsGetServerCommand(params string[] resultIds) 
    : ResultsServerCommand($"get {string.Join(" ", resultIds)}");

/// <summary>Deletes results by ID.</summary>
/// <param name="resultIds">IDs of the results.</param>
public sealed class ResultsDeleteServerCommand(params string[] resultIds) 
    : ResultsServerCommand($"delete {string.Join(" ", resultIds)}");

/// <summary>Requests results selected by time and class.</summary>
/// <param name="resultQuery">The results to select.</param>
public sealed class ResultsQueryServerCommand(ResultQuery resultQuery) 
    : ResultsServerCommand(CommandFormatter.FormatQuery("query", resultQuery));

/// <summary>Deletes results selected by time and class.</summary>
/// <param name="resultQuery">The results to select.</param>
public sealed class ResultsQueryDeleteServerCommand(ResultQuery resultQuery) 
    : ResultsServerCommand(CommandFormatter.FormatQuery("query delete", resultQuery));
    
    
/// <summary>Formats queries as command text.</summary>
internal static class CommandFormatter
{
    /// <summary>Formats a query.</summary>
    /// <param name="action">The command to put before the options.</param>
    /// <param name="query">The query to format.</param>
    public static string FormatQuery(string action, ResultQuery query)
    {
        var sb = new StringBuilder(action);

        if (query.MinTime.HasValue)
        {
            sb.Append($" --min {query.MinTime.Value}");
        }

        if (query.MaxTime.HasValue)
        {
            sb.Append($" --max {query.MaxTime.Value}");
        }

        if (query.Classes != null && query.Classes.Count > 0)
        {
            sb.Append(" --filter ").Append(string.Join(" ", query.Classes.Select(c => c.ClassName)));
        }

        return sb.ToString();
    }
}