using System;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>How one task parameter is drawn per episode (a fixed value, a range, choices, a ramp).</summary>
public abstract class ParamDistribution
{
    public abstract ParamDistributionKind Kind { get; }
    /// <summary>Writes the field's flat values (a vector2 field writes two).</summary>
    public abstract void Draw(Rng rng, Span<float> into);
    public abstract string Describe();
    /// <summary>The kind's id is written by the table; this writes the rest.</summary>
    public abstract void Write(StateWriter w);
}
