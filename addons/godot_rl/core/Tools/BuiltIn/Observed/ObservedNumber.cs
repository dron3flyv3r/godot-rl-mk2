namespace GodotRL.Tools.BuiltIn;

/// <summary>One number the agent saw. The values are the game's, or as the network saw them in a recording that does not know the ranges.</summary>
public sealed record ObservedNumber(int Place, string Name, string Observation) : Observed(Place, Name, Observation)
{
    /// <summary>What the game says the value can be; null when it has no range or the recording does not know it.</summary>
    public GameRange? Range { get; init; }

    /// <summary>Whether the recording says which values have a range.</summary>
    public required bool KnowsRange { get; init; }

    /// <summary>In how many steps it was no number: NaN or infinite. Nothing else counts those steps.</summary>
    public required int NotFinite { get; init; }

    /// <summary>NaN when it never was a number, and so is <see cref="Highest"/>.</summary>
    public required float Lowest { get; init; }
    public required float Highest { get; init; }

    /// <summary>In how many steps it was the lowest, and the highest, the network can see; 0 for a value without a range.</summary>
    public required int AtLow { get; init; }
    public required int AtHigh { get; init; }

    /// <summary>It took so few different values that it is a flag, a choice or a small count.</summary>
    public required bool HasFewValues { get; init; }

    /// <summary>How often each value came, over the whole range where there is one.</summary>
    public required Histogram Spread { get; init; }

    public bool HasEnds => Range is not null || !KnowsRange;
    /// <summary>The network saw one value. Two that differ may still round to the same <see cref="Lowest"/> and <see cref="Highest"/> in the game's units.</summary>
    public required bool NeverChanged { get; init; }

    public float ShareAtEnds => (float)(AtLow + AtHigh) / Steps;

    /// <summary>From the lowest to the highest value, as a share of the range; null without a range.</summary>
    public float? ShareOfRange => Range?.ShareOf(Lowest, Highest);
}
