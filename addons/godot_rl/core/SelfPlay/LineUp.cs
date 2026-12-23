using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.SelfPlay;

/// <summary>
/// The behaviors that play one side together, by name. Sides with the same set are the same line-up, so they share a pool
/// and a rating: a symmetric game has one line-up, hide and seek has two.
/// </summary>
public sealed class LineUp : IEquatable<LineUp>
{
    readonly string[] _behaviors;

    public LineUp(IEnumerable<string> behaviors)
    {
        ArgumentNullException.ThrowIfNull(behaviors);
        _behaviors = behaviors.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (_behaviors.Length == 0) throw new ArgumentException("A line-up needs at least one behavior.", nameof(behaviors));
    }

    /// <summary>In ordinal order, each once.</summary>
    public IReadOnlyList<string> Behaviors => _behaviors;

    public bool Has(string behavior) => Array.IndexOf(_behaviors, behavior) >= 0;

    public bool Equals(LineUp? other) => other is not null && _behaviors.AsSpan().SequenceEqual(other._behaviors);
    public override bool Equals(object? obj) => obj is LineUp other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (string behavior in _behaviors) hash.Add(behavior, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    public override string ToString() => string.Join(" + ", _behaviors);
}
