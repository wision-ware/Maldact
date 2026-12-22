using System.Globalization;

namespace Maldact.Core.Results;

/// <summary>
/// A point in a stream, given either as a UTC timestamp (absolute) or as an offset from the start of the stream
/// (relative).
/// </summary>
/// <remarks>
/// Ordering or subtracting an absolute and a relative time throws <see cref="InvalidOperationException"/>.
/// Comparing them for equality returns <see langword="false"/>.
/// </remarks>
public readonly struct StreamTime : IEquatable<StreamTime>, IComparable<StreamTime>
{
    private readonly long _ticks;
    
    /// <summary>Whether this is a UTC timestamp.</summary>
    public bool IsAbsolute { get; }

    /// <summary>Whether this is an offset from the start of the stream.</summary>
    public bool IsRelative => !IsAbsolute;

    /// <summary>Creates an absolute time.</summary>
    /// <param name="absoluteTime">The timestamp, converted to UTC.</param>
    public StreamTime(DateTime absoluteTime)
    {
        _ticks = absoluteTime.ToUniversalTime().Ticks; 
        IsAbsolute = true;
    }

    /// <summary>Creates a relative time.</summary>
    /// <param name="relativeTime">The offset from the start of the stream.</param>
    public StreamTime(TimeSpan relativeTime)
    {
        _ticks = relativeTime.Ticks;
        IsAbsolute = false;
    }

    /// <summary>Parses a time.</summary>
    /// <param name="timeString">
    /// A number (relative, in milliseconds), a time span such as <c>00:01:30</c> (relative), or a date and time
    /// such as <c>2026-01-31T12:00:00Z</c> (absolute). Tried in that order.
    /// </param>
    /// <exception cref="ArgumentException">The string is empty.</exception>
    /// <exception cref="FormatException">The string matches none of the formats.</exception>
    public StreamTime(string timeString)
    {
        if (string.IsNullOrWhiteSpace(timeString))
            throw new ArgumentException("Time string cannot be empty.", nameof(timeString));
        
        if (double.TryParse(timeString, NumberStyles.Any, CultureInfo.InvariantCulture, out double ms))
        {
            _ticks = TimeSpan.FromMilliseconds(ms).Ticks;
            IsAbsolute = false;
            return;
        }

        if (TimeSpan.TryParse(timeString, CultureInfo.InvariantCulture, out TimeSpan ts))
        {
            _ticks = ts.Ticks;
            IsAbsolute = false;
            return;
        }
        
        if (DateTime.TryParse(timeString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime dt))
        {
            _ticks = dt.ToUniversalTime().Ticks;
            IsAbsolute = true;
            return;
        }

        throw new FormatException($"Cannot parse '{timeString}' into a valid Absolute or Relative StreamTime.");
    }

    /// <summary>Gets the UTC timestamp.</summary>
    /// <exception cref="InvalidOperationException">The time is relative.</exception>
    public DateTime AsAbsolute()
    {
        if (!IsAbsolute) throw new InvalidOperationException("Cannot extract DateTime from a Relative StreamTime.");
        return new DateTime(_ticks, DateTimeKind.Utc);
    }

    /// <summary>Gets the offset from the start of the stream.</summary>
    /// <exception cref="InvalidOperationException">The time is absolute.</exception>
    public TimeSpan AsRelative()
    {
        if (IsAbsolute) throw new InvalidOperationException("Cannot extract TimeSpan from an Absolute StreamTime.");
        return new TimeSpan(_ticks);
    }
    
    /// <summary>The offset from the start of the stream, in milliseconds.</summary>
    /// <exception cref="InvalidOperationException">The time is absolute.</exception>
    public double TotalMilliseconds => IsAbsolute 
        ? throw new InvalidOperationException("Cannot get TotalMilliseconds from an Absolute StreamTime.") 
        : _ticks / (double)TimeSpan.TicksPerMillisecond;
    
    /// <summary>Moves a time forward.</summary>
    public static StreamTime operator +(StreamTime streamTime, TimeSpan relativeTime) => streamTime.IsAbsolute 
        ? new StreamTime(streamTime.AsAbsolute().Add(relativeTime)) 
        : new StreamTime(streamTime.AsRelative().Add(relativeTime));
    
    /// <summary>Moves a time back.</summary>
    public static StreamTime operator -(StreamTime streamTime, TimeSpan relativeTime) => streamTime.IsAbsolute 
        ? new StreamTime(streamTime.AsAbsolute().Subtract(relativeTime)) 
        : new StreamTime(streamTime.AsRelative().Subtract(relativeTime));

    /// <summary>Gets the time elapsed from <paramref name="right"/> to <paramref name="left"/>.</summary>
    /// <exception cref="InvalidOperationException">One time is absolute and the other relative.</exception>
    public static TimeSpan operator -(StreamTime left, StreamTime right)
    {
        EnsureCompatible(left, right);
        return TimeSpan.FromTicks(left._ticks - right._ticks);
    }
    
    /// <summary>Throws unless both times are absolute or both are relative.</summary>
    private static void EnsureCompatible(StreamTime a, StreamTime b)
    {
        if (a.IsAbsolute != b.IsAbsolute)
            throw new InvalidOperationException(
                $"Time format mismatch: Cannot compare an {(a.IsAbsolute ? "Absolute" : "Relative")} time with a {(b.IsAbsolute ? "Absolute" : "Relative")} time.");
    }
    
    public static bool operator <(StreamTime left, StreamTime right)
    {
        EnsureCompatible(left, right);
        return left._ticks < right._ticks;
    }
    
    public static bool operator >(StreamTime left, StreamTime right)
    {
        EnsureCompatible(left, right);
        return left._ticks > right._ticks;
    }
    
    public static bool operator <=(StreamTime left, StreamTime right)
    {
        EnsureCompatible(left, right);
        return left._ticks <= right._ticks;
    }

    public static bool operator >=(StreamTime left, StreamTime right)
    {
        EnsureCompatible(left, right);
        return left._ticks >= right._ticks;
    }
    
    public static bool operator ==(StreamTime left, StreamTime right) => 
        left.IsAbsolute == right.IsAbsolute && left._ticks == right._ticks;
    
    public static bool operator !=(StreamTime left, StreamTime right) => !(left == right);
    
    /// <inheritdoc />
    public int CompareTo(StreamTime other)
    {
        EnsureCompatible(this, other);
        return _ticks.CompareTo(other._ticks);
    }

    /// <inheritdoc />
    public bool Equals(StreamTime other) => this == other;
    
    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is StreamTime other && Equals(other);
    
    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(_ticks, IsAbsolute);

    /// <summary>Formats the time the same way in every culture, because clients and scripts read it.</summary>
    public override string ToString() => IsAbsolute
        ? AsAbsolute().ToString("O", CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{TotalMilliseconds} ms");
}