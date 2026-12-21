using Maldact.Core.ML;

namespace Maldact.Core.Results;

/// <summary>
/// Selects results by class and start time. Conditions left as <see langword="null"/> match everything.
/// </summary>
public record ResultQuery
{ 
    /// <summary>The classes to include.</summary>
    public IReadOnlySet<ClassificationClass>? Classes { get; init; }
    
    /// <summary>Earliest start time to include.</summary>
    public StreamTime? MinTime { get; init; }
    
    /// <summary>Latest start time to include.</summary>
    public StreamTime? MaxTime { get; init; }

    /// <inheritdoc />
    public virtual bool Equals(ResultQuery? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;

        bool classesEqual = (Classes, other.Classes) switch
        {
            (null, null) => true,
            (not null, not null) => Classes.Count == other.Classes.Count && Classes.All(other.Classes.Contains),
            _ => false
        };

        return classesEqual && MinTime == other.MinTime && MaxTime == other.MaxTime;
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(MinTime);
        hash.Add(MaxTime);
        
        if (Classes != null)
        {
            // XOR makes the hash independent of the set's iteration order
            int classHash = 0;
            foreach (var cls in Classes)
                classHash ^= cls.GetHashCode();
            hash.Add(classHash);
        }
        return hash.ToHashCode();
    }
}