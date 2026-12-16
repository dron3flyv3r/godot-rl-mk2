using System;
using System.Globalization;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// Linear from <see cref="From"/> to <see cref="To"/> over the first <see cref="Steps"/> steps of the stage that sets
/// it, then <see cref="To"/>; rounded when <see cref="Whole"/>. Drawn on its own (a played stage), it is at its end.
/// </summary>
public sealed class RampParam : ParamDistribution, IStageRamp
{
    internal const string FromKey = "from", ToKey = "to", StepsKey = "steps";
    readonly float[] _from, _to;

    public RampParam(float[] from, float[] to, long steps, bool whole = false)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (from.Length != to.Length) throw new ArgumentException($"A ramp's from has {from.Length} values and its to {to.Length}.", nameof(to));
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        _from = (float[])from.Clone();
        _to = (float[])to.Clone();
        Steps = steps;
        Whole = whole;
    }

    public ReadOnlySpan<float> From => _from;
    public ReadOnlySpan<float> To => _to;
    public long Steps { get; }
    public bool Whole { get; }
    public override ParamDistributionKind Kind => ParamDistributionKinds.Ramp;

    public ParamDistribution At(long stepsInStage)
    {
        double t = Math.Clamp(stepsInStage / (double)Steps, 0, 1);
        var value = new float[_from.Length];
        for (int i = 0; i < value.Length; i++)
        {
            double v = t >= 1 ? _to[i] : _from[i] + (_to[i] - _from[i]) * t;
            value[i] = (float)(Whole ? Math.Round(v, MidpointRounding.AwayFromZero) : v);
        }
        return new ConstantParam(value);
    }

    public override void Draw(Rng rng, Span<float> into) => _to.CopyTo(into);
    public override string Describe() =>
        $"ramp {ParamSlots.Text(_from)} → {ParamSlots.Text(_to)} over {Steps.ToString(CultureInfo.InvariantCulture)} steps";

    public override void Write(StateWriter w)
    {
        w.Floats(FromKey, _from);
        w.Floats(ToKey, _to);
        w.Long(StepsKey, Steps);
    }
}
