using System;

namespace GodotRL.Curriculum;

/// <summary>
/// The version of the table an episode drew from: a controller's table <c>n</c>, or a preview pin <c>n</c>.
/// <see cref="None"/>: no curriculum. Pinned tables never count for goals. GDScript carries the
/// <see cref="ToWire"/> value opaquely (from the draw into the decision array and the episode summary).
/// </summary>
public readonly record struct TableVersion
{
    TableVersion(int number, bool pinned)
    {
        Number = number;
        IsPinned = pinned;
    }

    /// <summary>0 = none; otherwise the table's number, counted per source.</summary>
    public int Number { get; }
    public bool IsPinned { get; }
    public static TableVersion None => default;
    public static TableVersion Controller(int n) => n >= 1 ? new(n, false) : throw new ArgumentOutOfRangeException(nameof(n));
    public static TableVersion Pinned(int n) => n >= 1 ? new(n, true) : throw new ArgumentOutOfRangeException(nameof(n));
    public bool IsNone => Number == 0;
    public bool CountsForGoals => Number > 0 && !IsPinned;

    /// <summary>One int for the wire and GDScript: <c>n</c> for a controller table, <c>-n</c> for a pin, 0 for none.</summary>
    public int ToWire() => IsPinned ? -Number : Number;
    public static TableVersion FromWire(int value) => value switch
    {
        0 => None,
        > 0 => Controller(value),
        _ => Pinned(-value),
    };
}
