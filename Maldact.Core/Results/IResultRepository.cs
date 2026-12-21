namespace Maldact.Core.Results;

/// <summary>Stores detected events.</summary>
public interface IResultRepository
{
    /// <summary>Adds results to the repository.</summary>
    /// <param name="results">The results to add.</param>
    Task SaveAsync(ResultEntry[] results);

    /// <summary>Gets results by ID. IDs that are not found are skipped.</summary>
    /// <param name="resultIds">The IDs to look up.</param>
    Task<ResultEntry[]> GetAsync(string[] resultIds);

    /// <summary>Gets the result with the latest start time, or <see langword="null"/> if there are none.</summary>
    Task<ResultEntry?> GetLatestAsync();

    /// <summary>Deletes results by ID. IDs that are not found are ignored.</summary>
    /// <param name="resultIds">The IDs to delete.</param>
    Task DeleteAsync(string[] resultIds);

    /// <summary>Gets the results that match a query, ordered by start time.</summary>
    /// <param name="query">The filter to apply.</param>
    Task<IEnumerable<ResultEntry>> QueryAsync(ResultQuery query);

    /// <summary>Deletes the results that match a query.</summary>
    /// <param name="query">The filter to apply.</param>
    Task QueryDeleteAsync(ResultQuery query);

    /// <summary>Deletes all results.</summary>
    Task ClearAsync();
    
    /// <summary>Gets the number of stored results.</summary>
    Task<int> GetCountAsync();
}