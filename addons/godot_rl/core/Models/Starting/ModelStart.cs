using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Observations;
using GodotRL.Policies;

namespace GodotRL.Models.Starting;

/// <summary>
/// One trainer's start from a trained model: its weights go into the policy (<see cref="WeightTransfer"/>), its observation
/// scaling into the transforms. <see cref="Report"/> says what was carried over; what does not fit is an error, and then the
/// behavior does not train.
/// </summary>
public sealed class ModelStart
{
    const int NamesShown = 8;

    readonly StartModel _start;
    readonly DiagnosticList _report = new();

    ModelStart(StartModel start) => _start = start;

    /// <summary>What was carried over and what to look out for (<see cref="StartCodes"/>); no errors.</summary>
    public IReadOnlyList<Diagnostic> Report => _report.All;

    /// <summary>Writes the model's weights over the policy's; null, with the reason in <paramref name="diagnostics"/>, when it does not fit.</summary>
    internal static ModelStart? Into(PolicyModel policy, StartModel start, int warmUp, TrainingConditions? conditions, DiagnosticList diagnostics)
    {
        if (policy is not GraphPolicy graph)
        {
            diagnostics.Error(StartCodes.NoMatch, start.Name, $"{policy.GetType().Name} is not built from a network graph, so no model can be loaded into it.");
            return null;
        }
        if (WeightTransfer.Plan(start.Model, graph, out var problem) is not { } transfer)
        {
            diagnostics.Error(StartCodes.NoMatch, start.Name, $"'{start.Name}' does not fit: {problem}");
            return null;
        }
        var actions = transfer.Apply(start.ExploreAgain);
        var result = new ModelStart(start);
        result.Describe(graph, transfer, actions, warmUp, conditions);
        return result;
    }

    /// <summary>The scaling, once the transforms are set up: each must take over its part, and nothing may be left.</summary>
    internal void Into(IReadOnlyList<ObservationTransform> transforms, ObservationSpec today, DiagnosticList diagnostics)
    {
        var scaling = new StartScaling(_start.Model, today);
        bool modelScales = scaling.HasLeft;
        if ((modelScales || transforms.Count > 0) && ChangedKind(_start.Model.Header.Observations, today) is { } changed)
        {
            diagnostics.Error(StartCodes.ScalingDiffers, _start.Name, changed.IsImage
                ? $"'{_start.Name}' was trained with '{changed.Name}' as an image, which is not scaled, and it is a tensor now; declare it with image() again."
                : $"'{_start.Name}' was trained with '{changed.Name}' as a tensor, which is scaled, and it is an image now; declare it with tensor() again.");
            return;
        }
        bool allTook = true;
        foreach (var transform in transforms) allTook &= transform.StartFrom(scaling);
        if (allTook && !scaling.HasLeft) return;
        diagnostics.Error(StartCodes.ScalingDiffers, _start.Name,
            !modelScales ? $"'{_start.Name}' was trained without observation scaling; turn Normalize Observations off."
            : transforms.Count == 0 ? $"'{_start.Name}' was trained with scaled observations; turn Normalize Observations on."
            : $"'{_start.Name}' was trained with other scaling settings; give Observation Clip the value it was trained with.");
    }

    /// <summary>An input the model read as an image and the agent does not write as one, or the other way round.</summary>
    static ObservationKey? ChangedKind(ObservationSpec saved, ObservationSpec today) =>
        saved.Inputs.FirstOrDefault(was => today.Inputs.Any(now => now.Name == was.Name && now.IsImage != was.IsImage));

    void Describe(GraphPolicy policy, WeightTransfer transfer, ActionStarts actions, int warmUp, TrainingConditions? conditions)
    {
        var (today, saved) = (policy.Observations, _start.Model.Header.Observations);
        var isNew = ValuesOf(today, transfer.NewObservations);
        var dropped = ObservationLabels.Readable(saved, ValuesOf(saved, transfer.DroppedObservations));
        var kept = ObservationLabels.Readable(today, Enumerable.Range(0, today.TotalSize).Except(isNew));
        var parts = new List<string> { $"Starts from '{_start.Name}'. Carried over: {Counted(kept.Count, "observation")}{Named(actions.Kept, "actions")}." };
        if (isNew.Count > 0) parts.Add($"New observations (no influence at first): {List(ObservationLabels.Readable(today, isNew))}.");
        if (actions.New.Count > 0) parts.Add($"New actions (untrained): {List(actions.New)}.");
        if (actions.Converted.Count > 0) parts.Add($"Acts nearly as before, because the algorithm shapes the action differently: {List(actions.Converted)}.");
        if (warmUp > 0) parts.Add($"The first {Counted(warmUp, "update")} train only the value estimate.");
        if (_start.ExploreAgain)
            parts.Add(actions.Exploring.Count > 0 ? $"Explores again: {List(actions.Exploring)}." : transfer.OwnHeads ? "Explore Again does nothing here: the network makes its own heads."
                : "Explore Again does nothing here: the algorithm sets how much the agent explores.");
        if (actions.OtherRanges.Count > 0)
            _report.Warn(StartCodes.OtherActionRange, _start.Name, $"The range changed: {List(actions.OtherRanges)}.");
        _report.Info(StartCodes.Loaded, _start.Name, string.Join(" ", parts));
        if (dropped.Count > 0)
            _report.Warn(StartCodes.DroppedObservations, _start.Name, $"'{_start.Name}' also used {List(dropped)}, which the agent no longer has; it may act differently at first.");
        if (_start.Model.Header.Training is { } was && conditions is { } now && was.DecisionsPerSecond != now.DecisionsPerSecond)
            _report.Warn(StartCodes.OtherDecisionPeriod, _start.Name,
                FormattableString.Invariant($"'{_start.Name}' was trained deciding {Rate(was)}; the agents now decide {Rate(now)}."));
    }

    static string Rate(TrainingConditions conditions) => conditions.OnRequest ? "when the game asks"
        : FormattableString.Invariant($"every {conditions.DecisionPeriod} ticks at {conditions.PhysicsTicksPerSecond} per second");

    static List<int> ValuesOf(ObservationSpec spec, IReadOnlySet<string> labels)
    {
        var all = ObservationLabels.Of(spec);
        return Enumerable.Range(0, all.Length).Where(i => labels.Contains(all[i])).ToList();
    }

    static string Counted(int count, string what) => FormattableString.Invariant($"{count} {what}{(count == 1 ? "" : "s")}");
    static string Named(IReadOnlyList<string> names, string what) => names.Count == 0 ? "" : $", {what} {List(names)}";

    static string List(IReadOnlyList<string> names) => names.Count <= NamesShown
        ? string.Join(", ", names)
        : string.Join(", ", names.Take(NamesShown)) + FormattableString.Invariant($" and {names.Count - NamesShown} more");
}
