using System;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// How many steps each agent contributes per round, and so each worker's fragment (its agents × <see cref="StepsPerAgent"/>)
/// and the update's size (all agents × it). A pure function of the layout and the settings, so reruns match.
/// </summary>
public readonly record struct FragmentPlan
{
    public FragmentPlan(int stepsPerAgent, int agents)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stepsPerAgent, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(agents, 1);
        StepsPerAgent = stepsPerAgent;
        Agents = agents;
    }

    public int StepsPerAgent { get; }
    public int Agents { get; }
    public int StepsPerUpdate => checked(StepsPerAgent * Agents);

    public int StepsOf(int workerAgents) => checked(StepsPerAgent * workerAgents);
}
