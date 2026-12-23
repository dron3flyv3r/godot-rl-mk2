using System;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Teams;

/// <summary>
/// Teams of one for a trainer nobody told about teams, such as one that trains a game written in plain C#: each decision is
/// a frame of its own. It remembers nothing between ticks, so a loaded trainer goes on as the saved one would.
/// </summary>
internal sealed class LoneTeams
{
    readonly TeamFrameLog _log;
    readonly StepTable _places;

    public LoneTeams(TeamRecord record)
    {
        _log = record.Log;
        var spec = new StepSpec();
        TeamColumns.AddTo(spec);
        _places = new StepTable(spec, 8);
    }

    /// <summary>The team columns of <paramref name="rows"/>, row by row; <paramref name="decide"/> is false for steps that only end.</summary>
    public StepTable Place(StepTable rows, bool decide)
    {
        _places.Count = rows.Count;
        bool canEnd = rows.Spec.Has(Std.Columns.Outcome);
        for (int i = 0; i < rows.Count; i++)
        {
            bool wasCutShort = canEnd && rows.At(Std.Columns.Outcome, i) == StepOutcome.Truncated;
            _places.At(TeamColumns.NextFrame, i) = wasCutShort ? FrameOf(rows.Row(Std.Columns.FinalObservation, i)) : TeamColumns.None;
            _places.At(TeamColumns.NextSlot, i) = wasCutShort ? 0 : TeamColumns.None;
            _places.At(TeamColumns.Frame, i) = decide ? FrameOf(rows.Row(Std.Columns.Observation, i)) : TeamColumns.None;
            _places.At(TeamColumns.Slot, i) = 0;
        }
        return _places;
    }

    public void Acted(StepTable rows)
    {
        for (int i = 0; i < rows.Count; i++)
            rows.Row(Std.Columns.Action, i).CopyTo(_log.Frames.Row(_log.Spec.Actions(0), _places.At(TeamColumns.Frame, i)));
    }

    int FrameOf(ReadOnlySpan<float> observation)
    {
        int frame = _log.Add(tick: 0);
        observation.CopyTo(_log.Frames.Row(_log.Spec.Observations(0), frame));
        _log.Frames.Row(_log.Spec.Plays(0), frame)[0] = 1;
        return frame;
    }
}
