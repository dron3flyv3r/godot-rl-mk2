using System.Linq;
using GodotRL.Actions;
using GodotRL.Models;
using GodotRL.Observations;

namespace GodotRL.Tools;

/// <summary>
/// Whether a model can be asked about recorded steps. The observations must be the same; of the actions only what they are: an algorithm that
/// gives them another head, or a choice that was relabeled, changes nothing in the recording.
/// </summary>
internal static class RecordingFit
{
    public static bool Fits(ObservationSpec observations, ActionSpec actions, ModelHeader model) =>
        observations.Equals(model.Observations)
        && actions.Branches.Count == model.Actions.Branches.Count
        && actions.Branches.Zip(model.Actions.Branches).All(pair => IsSame(pair.First, pair.Second));

    static bool IsSame(ActionBranch a, ActionBranch b) =>
        (a.Name ?? "") == (b.Name ?? "") && a.Kind == b.Kind && a.Size == b.Size && a.Range == b.Range;
}
