using System;
using System.Collections.Generic;
using GodotRL.Keys;
using GodotRL.Teams;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// The squared errors of a <see cref="TeamCritic"/> on a minibatch's steps: of its value, of its baseline when it has one, and
/// of the value for a member that no longer plays, on as many frames from the whole update: also those that only teammates saw.
/// </summary>
public sealed class TeamValueLoss(TeamRecord team, TeamReader reader, TeamCritic critic, TeamAdvantages advantages) : LossTerm
{
    public override LossGroupKey Group => LossGroupKey.Value;
    public override Metric Metric => Std.Metrics.ValueLoss;
    public override IReadOnlyList<StepColumn> Reads => [Std.Columns.Return];

    public override Tensor Compute(LossBatch b)
    {
        ArgumentNullException.ThrowIfNull(b);
        var (frames, slots) = PlacesOf(b);
        var returns = b.Get(Std.Columns.Return);
        var view = reader.Read(team.Frames, frames, slots);
        var loss = (critic.Values(view) - returns).Square().Mean();
        if (critic.Baselines(view) is { } baselines) loss += (baselines - returns).Square().Mean();
        return LaterLoss(b.Rows) is { } later ? loss + later : loss;
    }

    static (int[] Frames, int[] Slots) PlacesOf(LossBatch b)
    {
        var frames = new int[b.Rows];
        var slots = new int[b.Rows];
        for (int i = 0; i < b.Rows; i++)
        {
            frames[i] = b.At(TeamColumns.Frame, i);
            slots[i] = b.At(TeamColumns.Slot, i);
        }
        return (frames, slots);
    }

    Tensor? LaterLoss(int count)
    {
        var known = advantages.NextLaterFrames(count);
        if (known.Length == 0) return null;
        var gone = new int[known.Length];
        Array.Fill(gone, TeamColumns.None);
        var returns = Tensor.From(Array.ConvertAll(known, frame => advantages.LaterReturns[frame]), known.Length);
        return (critic.Values(reader.Read(team.Frames, known, gone)) - returns).Square().Mean();
    }
}
