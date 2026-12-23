using System;
using System.Collections.Generic;
using GodotRL.Data;
using GodotRL.Keys;
using GodotRL.Teams;
using GodotRL.Tensors;
using GodotRL.Training;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Generalized advantage estimation with a <see cref="TeamCritic"/>, at the start of an update. A step is followed along its
/// own agent's steps. Where the agent ended and its team played on, it goes on with what the team earned from there, so a
/// member gets credit for what comes after it. The critic learns that last view from <see cref="LaterReturns"/>.
/// </summary>
public sealed class TeamAdvantages
{
    const int RowsAtOnce = 1024;

    readonly TeamRecord _team;
    readonly TeamReader _reader;
    readonly TeamCritic _critic;
    readonly float _gamma, _lambda;
    readonly Dictionary<int, int> _nextRowOf = new();
    readonly List<int> _knownLater = new();
    int _atLater, _laterStride;

    public TeamAdvantages(AlgorithmSetup setup, TeamRecord team, TeamReader reader, TeamCritic critic, float gamma, float lambda)
    {
        ArgumentNullException.ThrowIfNull(setup);
        (_team, _reader, _critic, _gamma, _lambda) = (team, reader, critic, gamma, lambda);
        setup.Steps.Add(Std.Columns.Advantage);
        setup.Steps.Add(Std.Columns.Return);
    }

    /// <summary>What the critic expected at each step.</summary>
    public float[] Values { get; private set; } = [];
    /// <summary>Per frame: what the team earned from there on, for a member that no longer plays. NaN where that is not known.</summary>
    public float[] LaterReturns { get; private set; } = [];

    /// <summary>The next <paramref name="count"/> frames, at most, whose <see cref="LaterReturns"/> are known, spread over all of them, also those in which none of the own members decided.</summary>
    public int[] NextLaterFrames(int count)
    {
        var frames = new int[Math.Min(count, _knownLater.Count)];
        for (int i = 0; i < frames.Length; i++)
        {
            frames[i] = _knownLater[_atLater];
            _atLater = (_atLater + _laterStride) % _knownLater.Count;
        }
        return frames;
    }

    /// <summary>Writes <c>Advantage</c> and <c>Return</c> of every step.</summary>
    public void Compute(StepTable steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        using var _ = Autograd.NoGrad();
        var frames = steps.Column(TeamColumns.Frame);
        var slots = steps.Column(TeamColumns.Slot);
        var nextFrames = steps.Column(TeamColumns.NextFrame);
        var nextSlots = steps.Column(TeamColumns.NextSlot);
        Values = Judge(frames, slots, _critic.Values);
        var (later, laterAdvantages) = FollowTeams(isAsked: LeavesATeam(nextFrames, nextSlots));
        var next = NextRows(steps);
        var bootstraps = Bootstraps(steps, next);

        var rewards = steps.Column(Std.Columns.Reward);
        var advantages = steps.Column(Std.Columns.Advantage);
        var returns = steps.Column(Std.Columns.Return);
        for (int t = steps.Count - 1; t >= 0; t--)
        {
            float value = 0f, advantage = 0f;
            if (next[t] >= 0) (value, advantage) = (Values[next[t]], advantages[next[t]]);
            else if (nextFrames[t] != TeamColumns.None && nextSlots[t] == TeamColumns.None) (value, advantage) = (later[nextFrames[t]], laterAdvantages[nextFrames[t]]);
            else if (nextFrames[t] != TeamColumns.None) value = bootstraps[t];
            advantages[t] = rewards[t] + _gamma * value - Values[t] + _gamma * _lambda * advantage;
            returns[t] = advantages[t] + Values[t];
        }
        if (Judge(frames, slots, _critic.Baselines) is { Length: > 0 } baselines)
            for (int t = 0; t < steps.Count; t++) advantages[t] = returns[t] - baselines[t];
    }

    /// <summary>The team's own value and advantage at each frame, for a member that no longer plays; a frame lies as many discounts from the next as decisions fit between.</summary>
    (float[] Values, float[] Advantages) FollowTeams(bool isAsked)
    {
        var table = _team.Frames;
        int count = table.Count;
        var values = new float[count];
        var advantages = new float[count];
        LaterReturns = new float[count];
        Array.Fill(LaterReturns, float.NaN);
        _knownLater.Clear();
        if (_team.Spec.Slots == 1 && !isAsked) return (values, advantages);

        var all = new int[count];
        var gone = new int[count];
        for (int f = 0; f < count; f++) (all[f], gone[f]) = (f, TeamColumns.None);
        values = Judge(all, gone, _critic.Values);
        var next = table.Column(TeamSpec.Next);
        var ticks = table.Column(TeamSpec.Tick);
        var rewards = table.Column(TeamSpec.Reward);
        var over = table.Column(TeamSpec.Over);
        for (int f = count - 1; f >= 0; f--)
        {
            if (over[f] != 0) values[f] = rewards[f];
            if (next[f] == TeamColumns.None) continue;
            float decisions = (ticks[next[f]] - ticks[f]) / (float)_team.TicksPerDecision;
            advantages[f] = rewards[f] - values[f] + MathF.Pow(_gamma, decisions) * values[next[f]] + MathF.Pow(_gamma * _lambda, decisions) * advantages[next[f]];
            LaterReturns[f] = advantages[f] + values[f];
            _knownLater.Add(f);
        }
        _atLater = 0;
        _laterStride = StrideThrough(_knownLater.Count);
        return (values, advantages);
    }

    static bool LeavesATeam(ReadOnlySpan<int> nextFrames, ReadOnlySpan<int> nextSlots)
    {
        for (int t = 0; t < nextFrames.Length; t++)
            if (nextFrames[t] != TeamColumns.None && nextSlots[t] == TeamColumns.None) return true;
        return false;
    }

    static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    /// <summary>A step near the golden section of <paramref name="count"/> that visits every place before any again.</summary>
    static int StrideThrough(int count)
    {
        int stride = Math.Max(1, (int)(count * 0.618f));
        while (Gcd(stride, Math.Max(1, count)) != 1) stride++;
        return stride;
    }

    /// <summary>Each step's next one by the same agent, when the update holds it: the one decided in the frame this one led to.</summary>
    int[] NextRows(StepTable steps)
    {
        var agents = steps.Column(Std.Columns.Agent);
        var frames = steps.Column(TeamColumns.Frame);
        var nextFrames = steps.Column(TeamColumns.NextFrame);
        var outcomes = steps.Column(Std.Columns.Outcome);
        var next = new int[steps.Count];
        _nextRowOf.Clear();
        for (int t = steps.Count - 1; t >= 0; t--)
        {
            bool follows = outcomes[t] == StepOutcome.Continued && _nextRowOf.TryGetValue(agents[t], out int row) && frames[row] == nextFrames[t];
            next[t] = follows ? _nextRowOf[agents[t]] : -1;
            _nextRowOf[agents[t]] = t;
        }
        return next;
    }

    /// <summary>The value of what follows a step whose agent plays on beyond the update's steps, or was cut short.</summary>
    float[] Bootstraps(StepTable steps, int[] next)
    {
        var nextFrames = steps.Column(TeamColumns.NextFrame);
        var nextSlots = steps.Column(TeamColumns.NextSlot);
        List<int> rows = [], frames = [], slots = [];
        for (int t = 0; t < steps.Count; t++)
        {
            if (next[t] >= 0 || nextFrames[t] == TeamColumns.None || nextSlots[t] == TeamColumns.None) continue;
            rows.Add(t);
            frames.Add(nextFrames[t]);
            slots.Add(nextSlots[t]);
        }
        var judged = Judge(frames.ToArray(), slots.ToArray(), _critic.Values);
        var bootstraps = new float[steps.Count];
        for (int i = 0; i < rows.Count; i++) bootstraps[rows[i]] = judged[i];
        return bootstraps;
    }

    /// <summary>What <paramref name="critic"/> says of every row, a batch at a time; empty when it has nothing to say.</summary>
    float[] Judge(ReadOnlySpan<int> frames, ReadOnlySpan<int> slots, Func<TeamView, Tensor?> critic)
    {
        var values = new float[frames.Length];
        for (int at = 0; at < frames.Length; at += RowsAtOnce)
        {
            int count = Math.Min(RowsAtOnce, frames.Length - at);
            if (critic(_reader.Read(_team.Frames, frames.Slice(at, count), slots.Slice(at, count))) is not { } judged) return [];
            judged.Read().CopyTo(values.AsSpan(at, count));
        }
        return values;
    }
}
