using System;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary><c>choice</c>: one of several values of any field, by weight.</summary>
sealed class ChoiceParamKind : ParamDistributionKind
{
    public override string Id => "choice";
    public override string Label => "Choice";
    public override bool Accepts(FieldSlot field) => true;

    public override ParamDistribution Read(StateReader r, FieldSlot field, DiagnosticList diagnostics)
    {
        var options = r.Floats(ChoiceParam.OptionsKey).ToArray();
        var weights = r.Doubles(ChoiceParam.WeightsKey).ToArray();
        if (options.Length == 0 || options.Length % field.Size != 0)
        {
            diagnostics.Error(CurriculumCodes.BadValue, field.Name, $"{field.Label}: a choice needs at least one option.");
            return new ConstantParam(new float[field.Size]);
        }
        for (int i = 0; i < options.Length / field.Size; i++)
            ParamSlots.Fits(field, options.AsSpan(i * field.Size, field.Size), $"option {i}", diagnostics);
        try
        {
            return new ChoiceParam(options, field.Size, weights);
        }
        catch (ArgumentException problem)
        {
            diagnostics.Error(CurriculumCodes.BadValue, field.Name, $"{field.Label}: {problem.Message.Split(" (Parameter")[0]}");
            return new ChoiceParam(options, field.Size);
        }
    }
}
