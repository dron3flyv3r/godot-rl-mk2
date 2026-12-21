using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.NN.Graphs;
using GodotRL.Policies;
using GodotRL.Seeding;

namespace GodotRL.Algorithms;

/// <summary>
/// The starting weights of a graph policy (Engstrom et al. 2020): orthogonal, gain √2 in the body, 0.01 for the
/// actor's head nodes, 1 for the critic's. A head node is one the plugin added for a head, or the node a script's own
/// <c>heads()</c> gives a head from (it is the script's, so its part stays the body).
/// </summary>
internal static class PolicyInit
{
    public const float BodyGain = 1.41421356f, ActorHeadGain = 0.01f, CriticHeadGain = 1f;

    /// <summary>A graph policy starts from zeros and gets this; any other policy keeps the weights its source gave it.</summary>
    public static void Default(PolicyModel policy, Rng rng)
    {
        if (policy is not GraphPolicy graph) return;
        var network = graph.Network.Graph;
        foreach (var (id, module) in graph.Network.NamedChildren())
            module.Initialize(InitScheme.Orthogonal(GainOf(network, id)), rng);
    }

    /// <summary>A head's gain for a head node (by the head's branch), else the body's; a node without info (a graph written by hand) is body.</summary>
    static float GainOf(NetworkGraph graph, string id)
    {
        foreach (var output in graph.Outputs)
            if (output.Node == id) return HeadGain(output.Head.Branch);
        return graph.FindNode(id)?.Info is { Part: GraphPart.Head } info ? HeadGain(info.Branch) : BodyGain;
    }

    static float HeadGain(BranchGroup branch) => branch == BranchGroup.Critic ? CriticHeadGain : ActorHeadGain;
}
