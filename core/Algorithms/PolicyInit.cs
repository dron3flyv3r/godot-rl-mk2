using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Policies;
using GodotRL.Seeding;

namespace GodotRL.Algorithms;

/// <summary>
/// The starting weights of a graph policy (Engstrom et al. 2020): orthogonal, gain √2 in the body, 0.01 for the
/// actor's head nodes, 1 for the critic's.
/// </summary>
internal static class PolicyInit
{
    public const float BodyGain = 1.41421356f, ActorHeadGain = 0.01f, CriticHeadGain = 1f;

    /// <summary>A graph policy starts from zeros and gets this; any other policy keeps the weights its source gave it.</summary>
    public static void Default(PolicyModel policy, Rng rng)
    {
        if (policy is not GraphPolicy graph) return;
        foreach (var (id, module) in graph.Network.NamedChildren())
            module.Initialize(InitScheme.Orthogonal(GainOf(graph.Network.Graph.FindNode(id)?.Tag)), rng);
    }

    static float GainOf(NodeTag? tag) => tag is { Role: NodeRole.Head } head
        ? head.Branch == BranchGroup.Critic ? CriticHeadGain : ActorHeadGain
        : BodyGain;
}
