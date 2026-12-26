using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What a check found: how serious it is, what it means and what to try, and the lines behind it.</summary>
public sealed record HealthReading(HealthLevel Level, string Meaning, params IReadOnlyList<Series> Lines)
{
    /// <summary>What to change first; empty when nothing needs to.</summary>
    public string Try { get; init; } = "";

    /// <summary>There are too few points to say anything.</summary>
    public static HealthReading TooEarly(params IReadOnlyList<Series> lines) => new(HealthLevel.TooEarly, "Too early to tell.", lines);
}
