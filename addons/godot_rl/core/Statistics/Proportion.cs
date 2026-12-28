using System;

namespace GodotRL.Statistics;

/// <summary>How often something happened: how many times out of how many.</summary>
public readonly record struct Proportion
{
    public Proportion(int hits, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegative(hits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hits, count);
        (Hits, Count) = (hits, count);
    }

    public int Hits { get; }
    public int Count { get; }
    public double Share => (double)Hits / Count;

    /// <summary>Where the true share most likely is: the Wilson score interval (Wilson 1927). Unlike the textbook formula it does not call 20 of 20 certain.</summary>
    public Interval MostLikely()
    {
        const double z = Interval.StandardErrors;
        double n = Count, p = Share, spread = 1 + z * z / n;
        double middle = (p + z * z / (2 * n)) / spread;
        double reach = z * Math.Sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / spread;
        return new Interval(Hits == 0 ? 0 : middle - reach, Hits == Count ? 1 : middle + reach);
    }

    /// <summary>Where this share minus <paramref name="other"/> most likely is: Newcombe's interval from the two Wilson intervals (1998, his method 10).</summary>
    public Interval Minus(Proportion other)
    {
        Interval own = MostLikely(), others = other.MostLikely();
        double difference = Share - other.Share;
        return new Interval(
            difference - Math.Sqrt(Square(Share - own.Low) + Square(others.High - other.Share)),
            difference + Math.Sqrt(Square(own.High - Share) + Square(other.Share - others.Low)));
    }

    static double Square(double value) => value * value;
}
