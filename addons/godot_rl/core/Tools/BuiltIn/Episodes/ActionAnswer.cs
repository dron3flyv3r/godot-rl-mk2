using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What an action was, or would be: the probability of every choice, or its values as the agent gets them.</summary>
/// <param name="Label">Whose answer it is, such as "without it".</param>
sealed record ActionAnswer(string Label, IReadOnlyList<float> Values, TextTone Tone = TextTone.Normal)
{
    /// <summary>What a model says, from the parameters of one row and what was allowed there (<see cref="Recording.Masks"/>).</summary>
    public static ActionAnswer Of(string label, ExplainedOutput output, Tensor parameters, Tensor? mask, TextTone tone = TextTone.Normal)
    {
        if (output.IsChoice) return new ActionAnswer(label, output.Probabilities(parameters, mask), tone);
        var range = output.Action.Branch.Range;
        return new ActionAnswer(label, Array.ConvertAll(output.Values(parameters).ToArray(), value => range.High > range.Low ? Math.Clamp(value, range.Low, range.High) : value), tone);
    }

    /// <summary>What the agent did in the recording. For an action of values only.</summary>
    public static ActionAnswer Recorded(string label, ExplainedOutput output, RecordedStep step, TextTone tone = TextTone.Normal)
    {
        var slot = output.Model.Header.Actions.Layout.Slots[output.Action.Index];
        return new ActionAnswer(label, [.. step.Action.Skip(slot.Value).Take(slot.ValueSize)], tone);
    }
}
