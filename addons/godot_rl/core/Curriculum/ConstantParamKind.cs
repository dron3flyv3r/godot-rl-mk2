using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary><c>constant</c>: one value for every field.</summary>
sealed class ConstantParamKind : ParamDistributionKind
{
    public override string Id => "constant";
    public override string Label => "Constant";
    public override bool Accepts(FieldSlot field) => true;

    public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
    {
        var value = r.Floats(ConstantParam.ValueKey).ToArray();
        ParamSlots.Fits(field, value, "the constant", diagnostics);
        return new ConstantParam(value);
    }
}
