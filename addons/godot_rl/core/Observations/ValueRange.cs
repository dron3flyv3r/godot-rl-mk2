namespace GodotRL.Observations;

/// <summary>Values <see cref="Start"/> to <see cref="End"/> (exclusive) of one flat observation.</summary>
public readonly record struct ValueRange(int Start, int Count)
{
    public int End => Start + Count;
}
