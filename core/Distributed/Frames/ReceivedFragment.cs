using System;
using GodotRL.Data;
using GodotRL.Keys;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// One worker's fragment as the learner keeps it until it is trained on: the worker, the learner's round it belongs to,
/// the policy version it was taken with, its steps (a pooled table) and its statistic deltas and scene reports (copied,
/// since a received message is valid during its dispatch only).
/// </summary>
internal sealed class ReceivedFragment
{
    public ReceivedFragment(int worker, int round, int version, StepTable steps, byte[] deltas, byte[] reports)
    {
        Worker = worker;
        Round = round;
        Version = version;
        Steps = steps;
        Deltas = deltas;
        Reports = reports;
    }

    public int Worker { get; }
    public int Round { get; }
    public int Version { get; }
    public StepTable Steps { get; }
    public byte[] Deltas { get; }
    public byte[] Reports { get; }

    /// <summary>The distinct agents whose steps it holds (the worker's agents of this behavior); <paramref name="seen"/> is scratch, grown as needed.</summary>
    public int CountAgents(ref bool[] seen)
    {
        if (!Steps.Spec.Has(Std.Columns.Agent)) return 0;
        var agents = Steps.Column(Std.Columns.Agent);
        int count = 0;
        foreach (int agent in agents)
        {
            if (agent < 0) continue;
            if (agent >= seen.Length) Array.Resize(ref seen, Math.Max(agent + 1, seen.Length * 2));
            if (seen[agent]) continue;
            seen[agent] = true;
            count++;
        }
        foreach (int agent in agents)
            if (agent >= 0) seen[agent] = false;
        return count;
    }
}
