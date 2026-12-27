using System.Collections.Generic;
using System.Linq;
using GodotRL.Tensors;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the agent did at a step, or with another model than the one that played, what the model would do.</summary>
sealed class StepAction
{
    public const string OnlyChoice = "It was the only choice allowed.";

    readonly ExplainedOutput _output;
    readonly RecordedStep _step;
    readonly bool _played;
    readonly ActionAnswer _model;

    public StepAction(ExplainedOutput output, Recording recording, RecordedStep step, Tensor parameters, Tensor? memory)
    {
        var mask = recording.Masks([step]);
        _output = output.At(step, recording, memory);
        _step = step;
        _played = recording.IsOf(output.Model);
        _model = ActionAnswer.Of(_played ? output.Action.Label : "this model", output, parameters, mask);
        IsForced = output.IsChoice && output.Allowed(mask).Count(allowed => allowed) == 1;
    }

    /// <summary>The game allowed one choice only, so nothing the agent saw decided it.</summary>
    public bool IsForced { get; }

    public string Title => (_played ? "What it did" : "What this model would do") + (_output.IsChoice ? $": {Words}" : "");

    /// <summary>The choice by its name, or the values.</summary>
    public string Words => _output.Choice is { } choice && _output.IsChoice ? ActionWords.ChoiceOf(_output.Action, choice) : ActionWords.ValuesOf(Shown.Values);

    /// <summary>How likely the model finds the choice among those allowed; empty for values.</summary>
    public string Certainty => IsForced ? "the only choice allowed"
        : _output.Choice is { } choice && _output.IsChoice ? $"{ActionWords.PercentOf(_model.Values[choice])} sure" : "";

    public Result Result => ActionResult.Of(_output, Answers);

    IReadOnlyList<ActionAnswer> Answers => _output.IsChoice || _played ? [Shown] : [_model, Recorded("in the recording", TextTone.Warning)];

    ActionAnswer Shown => _played && !_output.IsChoice ? Recorded(_output.Action.Label) : _model;

    ActionAnswer Recorded(string label, TextTone tone = TextTone.Normal) => ActionAnswer.Recorded(label, _output, _step, tone);
}
