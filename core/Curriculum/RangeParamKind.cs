using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary><c>range</c>: uniform between two values of any field (a discrete field draws among its choices between them).</summary>
sealed class RangeParamKind : ParamDistributionKind
{
    public override string Id => "range";
    public override string Label => "Range";
    public override bool Accepts(FieldSlot field) => true;

    public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
    {
        var min = r.Floats(RangeParam.MinKey).ToArray();
        var max = r.Floats(RangeParam.MaxKey).ToArray();
        if (ParamSlots.Fits(field, min, "the range's min", diagnostics) & ParamSlots.Fits(field, max, "the range's max", diagnostics))
            for (int i = 0; i < min.Length; i++)
                if (min[i] > max[i])
                {
                    diagnostics.Error(CurriculumCodes.BadValue, field.Name,
                        $"{field.Label}: the range's min {ParamSlots.Text(min)} is above its max {ParamSlots.Text(max)}.");
                    break;
                }
        return min.Length == max.Length ? new RangeParam(min, max, ParamSlots.IsWhole(field)) : new ConstantParam(min);
    }
}
