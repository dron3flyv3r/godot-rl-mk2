using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Models;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// How a model reads recorded steps, by the rule the game plays it with (runtime/agents/inference_source.gd): inputs of the same shapes, whatever their
/// names, and the same actions, found by name. A range may differ: the values are rescaled to the model's.
/// </summary>
internal sealed class RecordingFit
{
    readonly ActionSpec _recorded, _model;

    /// <summary>The recorded action of each of the model's.</summary>
    readonly int[] _branches;

    RecordingFit(ActionSpec recorded, ActionSpec model, int[] branches, bool hasSameNames)
    {
        (_recorded, _model, _branches) = (recorded, model, branches);
        ChangesNothing = hasSameNames && model.Layout.MaskSize == recorded.Layout.MaskSize
            && Enumerable.Range(0, branches.Length).All(i => branches[i] == i && recorded.Branches[i].Range == model.Branches[i].Range);
    }

    public bool ChangesNothing { get; }

    /// <summary>Null when the model cannot be asked about them.</summary>
    public static RecordingFit? Of(ObservationSpec observations, ActionSpec actions, ModelHeader model)
    {
        if (!ShapesOf(observations).SequenceEqual(ShapesOf(model.Observations))) return null;
        if (actions.Branches.Count != model.Actions.Branches.Count) return null;
        bool byName = model.Actions.Branches.All(branch => !string.IsNullOrEmpty(branch.Name));
        int[] branches = [.. model.Actions.Branches.Select((branch, place) => byName ? PlaceOf(branch, actions) : place)];
        bool isSame = branches.Zip(model.Actions.Branches).All(pair => pair.First >= 0 && IsSame(actions.Branches[pair.First], pair.Second));
        return isSame ? new RecordingFit(actions, model.Actions, branches, observations.Equals(model.Observations)) : null;
    }

    public RecordedEpisode Read(RecordedEpisode episode)
    {
        var read = new RecordedEpisode(episode.Number, episode.Agent) { Ending = episode.Ending };
        int[] starts = RecordedMask.StartsOf(_recorded);
        foreach (var step in episode.Steps) read.Add(step.Packed, MaskOf(step, starts), ActionOf(step), step.Reward);
        return read;
    }

    byte[] MaskOf(RecordedStep step, int[] starts) =>
        [.. _branches.SelectMany(branch => step.Mask.AsSpan(starts[branch], RecordedMask.SizeOf(_recorded.Branches[branch])).ToArray())];

    float[] ActionOf(RecordedStep step) => [.. _branches.SelectMany((branch, place) => ValuesOf(step, branch, _model.Branches[place].Range))];

    IEnumerable<float> ValuesOf(RecordedStep step, int branch, ContinuousRange to)
    {
        var slot = _recorded.Layout.Slots[branch];
        var values = step.Action.Skip(slot.Value).Take(slot.ValueSize);
        var from = slot.Range;
        return _recorded.Branches[branch].Kind == ActionBranchKind.Discrete || from == to || from.High <= from.Low ? values
            : values.Select(value => to.Low + (value - from.Low) * (to.High - to.Low) / (from.High - from.Low));
    }

    static IEnumerable<Shape> ShapesOf(ObservationSpec observations) => observations.Inputs.Select(observations.ShapeOf);

    static int PlaceOf(ActionBranch wanted, ActionSpec actions)
    {
        for (int i = 0; i < actions.Branches.Count; i++)
            if (actions.Branches[i].Name == wanted.Name) return i;
        return -1;
    }

    static bool IsSame(ActionBranch a, ActionBranch b) => a.Kind == b.Kind && a.Size == b.Size;
}
