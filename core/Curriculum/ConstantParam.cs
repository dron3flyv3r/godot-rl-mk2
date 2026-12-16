using System;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>Always the same value: the field's flat form (a choice index for a discrete field).</summary>
public sealed class ConstantParam : ParamDistribution
{
    internal const string ValueKey = "value";
    readonly float[] _value;

    public ConstantParam(params float[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = (float[])value.Clone();
    }

    public ReadOnlySpan<float> Value => _value;
    public override ParamDistributionKind Kind => ParamDistributionKinds.Constant;
    public override void Draw(Rng rng, Span<float> into) => _value.CopyTo(into);
    public override string Describe() => ParamSlots.Text(_value);
    public override void Write(StateWriter w) => w.Floats(ValueKey, _value);
}
