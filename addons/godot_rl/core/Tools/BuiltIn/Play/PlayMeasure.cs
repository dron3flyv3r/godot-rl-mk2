using System;
using System.Collections.Generic;
using System.Threading;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.Statistics;

namespace GodotRL.Tools.BuiltIn;

/// <summary>
/// One number that says how a model played, shown by Play results. A new one is one public class that derives from <see cref="MeanPlayMeasure"/> or
/// <see cref="SharePlayMeasure"/>; nothing lists them. Its <see cref="Descriptor.Label"/> is the heading.
/// </summary>
public abstract class PlayMeasure : Descriptor
{
    private protected PlayMeasure() { }

    /// <summary>Lower comes first.</summary>
    public virtual int Order => 100;

    /// <summary>What it is counted in: "steps per episode".</summary>
    public abstract string Unit { get; }

    /// <summary>What a model with more of it does than another, and one with less: "Longer episodes".</summary>
    public abstract string More { get; }
    public abstract string Less { get; }

    /// <summary>False leaves the measure off the page, for a game that has nothing to measure.</summary>
    public virtual bool IsGiven(IReadOnlyList<PlayedEpisodes> all) => true;

    /// <summary>How the page writes its values.</summary>
    public virtual MetricFormat Format => MetricFormat.Number;

    internal abstract double ValueOf(PlayedEpisodes played);
    internal abstract Interval MostLikely(PlayedEpisodes played, CancellationToken cancellation);
    internal abstract Interval Difference(PlayedEpisodes played, PlayedEpisodes other, CancellationToken cancellation);

    /// <summary>With fewer episodes, <see cref="MostLikely"/> would be far too sure.</summary>
    internal abstract int EnoughForInterval { get; }

    /// <summary>What the value is of, in front of where it most likely is: "45 of 47".</summary>
    internal abstract string About(PlayedEpisodes played);

    /// <summary>A value as text: "70" or "96%".</summary>
    internal abstract string Write(double value, int digits = NumberWords.UsualDigits);
    /// <summary>A written value with the word for what it counts: "70 steps".</summary>
    internal virtual string WithNoun(string written) => written;
    /// <summary>How large a difference is, from and to: "5 to 24 steps".</summary>
    internal abstract string WriteDifference(double from, double to);
}
