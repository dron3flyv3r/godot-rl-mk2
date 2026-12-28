namespace GodotRL.Statistics;

/// <summary>Where a true value most likely is: a method that gives 95% intervals is right 19 times in 20.</summary>
public readonly record struct Interval(double Low, double High)
{
    /// <summary>The part of the intervals of this library that hold the true value.</summary>
    public const double Confidence = 0.95;

    /// <summary>How many standard errors a 95% interval of a normal distribution reaches to each side.</summary>
    internal const double StandardErrors = 1.959963984540054;

    /// <summary>False when one of the values it was worked out from was no number.</summary>
    public bool IsFinite => double.IsFinite(Low) && double.IsFinite(High);

    public bool Contains(double value) => Low <= value && value <= High;
}
