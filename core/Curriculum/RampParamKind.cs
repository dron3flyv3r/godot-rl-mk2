using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary><c>ramp</c>: from one value to another over a stage's first steps, for any field (a discrete one steps through its choices).</summary>
sealed class RampParamKind : ParamDistributionKind
{
    public override string Id => "ramp";
    public override string Label => "Ramp";
    public override bool Accepts(FieldSlot field) => true;

    public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
    {
        var from = r.Floats(RampParam.FromKey).ToArray();
        var to = r.Floats(RampParam.ToKey).ToArray();
        long steps = r.Has(RampParam.StepsKey) ? r.Long(RampParam.StepsKey) : 0;
        bool fits = ParamSlots.Fits(field, from, "the ramp's from", diagnostics) & ParamSlots.Fits(field, to, "the ramp's to", diagnostics);
        if (steps < 1)
        {
            diagnostics.Error(CurriculumCodes.BadValue, field.Name, $"{field.Label}: a ramp needs at least 1 step, not {steps}.");
            steps = 1;
        }
        return fits ? new RampParam(from, to, steps, ParamSlots.IsWhole(field)) : new ConstantParam(to);
    }
}
