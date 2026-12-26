using System;
using GodotRL.Actions;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// Whether a trainer can use what the game wrote: images from 0 to 1, and masks that allow a choice. It runs before a tick
/// changes anything, so a refused tick (a <see cref="DiagnosticException"/>) leaves the trainer as it was. A trainer hands out its
/// own (<c>Get&lt;StepCheck&gt;()</c>), for a caller that keeps something of its own beside the steps.
/// </summary>
public sealed class StepCheck
{
    readonly ActionLayout _actions;
    readonly RowPacking? _images;

    internal StepCheck(ActionLayout actions, StepSpec steps)
    {
        _actions = actions;
        _images = steps.PackingAt(steps.RequireIndex(Std.Columns.Observation));
    }

    /// <summary>The rows of agents that decide, with the final observations of the steps that ended.</summary>
    public void Decisions(StepTable rows)
    {
        Masks(rows);
        Observations(rows);
    }

    /// <summary>The images alone: the observations, and the final ones of the steps that ended.</summary>
    public void Observations(StepTable rows)
    {
        if (_images is null) return;
        for (int row = 0; row < rows.Count; row++) Images(rows, Std.Columns.Observation, row);
        Ended(rows);
    }

    /// <summary>The final observations of the steps that ended.</summary>
    public void Ended(StepTable rows)
    {
        if (_images is null || !rows.Spec.Has(Std.Columns.Outcome) || !rows.Spec.Has(Std.Columns.FinalObservation)) return;
        for (int row = 0; row < rows.Count; row++) Ended(rows, row);
    }

    /// <summary>The final observation of one step, when it ended.</summary>
    public void Ended(StepTable rows, int row)
    {
        if (_images is not null && rows.At(Std.Columns.Outcome, row) != StepOutcome.Continued) Images(rows, Std.Columns.FinalObservation, row);
    }

    void Images(StepTable rows, StepColumn<float> column, int row)
    {
        var values = rows.Row(column, row);
        if (!_images!.HoldsImages(values)) throw StepTable.BadImage(column, _images.FirstBadValue(values, 0));
    }

    /// <summary>A batch without masks counts as one that allows nothing: its zeros are what would be read.</summary>
    void Masks(StepTable rows)
    {
        if (_actions.MaskSize == 0) return;
        bool hasMasks = rows.Spec.Has(Std.Columns.Mask);
        for (int row = 0; row < rows.Count; row++)
            foreach (var slot in _actions.Slots)
                if (slot.MaskSize > 0 && !(hasMasks && AllowsAny(rows.Row(Std.Columns.Mask, row).Slice(slot.Mask, slot.MaskSize))))
                    throw DiagnosticException.Of(AlgorithmTrainer.NoAllowedAction, "agent " + rows.At(Std.Columns.Agent, row),
                        $"The mask of action branch {slot.Index} allows no choice; write 1 for every allowed choice.");
    }

    static bool AllowsAny(ReadOnlySpan<byte> mask) => mask.ContainsAnyExcept((byte)0);
}
