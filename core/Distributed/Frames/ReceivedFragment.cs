using GodotRL.Data;

namespace GodotRL.Distributed.Frames;

/// <summary>
/// One worker's fragment as the learner keeps it until it is trained on: the worker, the learner's round it belongs to,
/// the policy version it was taken with, the agents the worker runs of this behavior, its steps (a pooled table) and its
/// statistic deltas and scene reports (copied, since a received message is valid during its dispatch only).
/// </summary>
internal sealed class ReceivedFragment
{
    public ReceivedFragment(int worker, int round, int version, int agents, StepTable steps, byte[] deltas, byte[] reports)
    {
        Worker = worker;
        Round = round;
        Version = version;
        Agents = agents;
        Steps = steps;
        Deltas = deltas;
        Reports = reports;
    }

    public int Worker { get; }
    public int Round { get; }
    public int Version { get; }
    /// <summary>The worker's active agents of this behavior when it sent the fragment (its trainer's <see cref="ActiveAgents"/>).</summary>
    public int Agents { get; }
    public StepTable Steps { get; }
    public byte[] Deltas { get; }
    public byte[] Reports { get; }
}
