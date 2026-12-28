namespace GodotRL.Tools;

/// <summary>The lowest and the highest value an observation can have in the game. The network sees it scaled: -1 is the lowest and 1 the highest.</summary>
public readonly record struct GameRange(float Low, float High)
{
    /// <summary>The value the game gave for what the network saw.</summary>
    public float ToGame(float scaled) => (float)(Low + (scaled + 1.0) / 2.0 * ((double)High - Low));

    /// <summary>How much of the range lies between two of its values.</summary>
    public float ShareOf(float lowest, float highest) => (float)(((double)highest - lowest) / ((double)High - Low));

    /// <summary>What the network sees of a value of the game.</summary>
    public float ToScaled(float value) => (float)((value - (double)Low) / ((double)High - Low) * 2.0 - 1.0);
}
