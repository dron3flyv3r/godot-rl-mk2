using System;
using System.Linq;
using GodotRL.Keys;
using GodotRL.NN;
using GodotRL.Policies;
using GodotRL.Seeding;

namespace GodotRL.Algorithms;

/// <summary>
/// The starting weights of a graph policy (Engstrom et al. 2020): orthogonal, gain √2 in the body, 0.01 for the
/// actor's head layers, 1 for the critic's. The head layers are those <see cref="HeadLayers"/> finds: the plugin's head
/// nodes, and the layers that make each output of a script's own <c>heads()</c> (they are the script's, so their part
/// stays the body).
/// </summary>
internal static class PolicyInit
{
    public const float BodyGain = 1.41421356f, ActorHeadGain = 0.01f, CriticHeadGain = 1f;

    /// <summary>A graph policy starts from zeros and gets this; any other policy keeps the weights its source gave it.</summary>
    public static void Default(PolicyModel policy, Rng rng)
    {
        if (policy is not GraphPolicy graph) return;
        var modules = graph.Network.NamedChildren().ToArray();
        var weighted = modules.Where(m => m.Value.ParameterCount() > 0).Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
        var heads = HeadLayers.Of(graph.Network.Graph, weighted);
        foreach (var (id, module) in modules)
            module.Initialize(InitScheme.Orthogonal(heads.TryGetValue(id, out var branch) ? HeadGain(branch) : BodyGain), rng);
    }

    static float HeadGain(BranchGroup branch) => branch == BranchGroup.Critic ? CriticHeadGain : ActorHeadGain;
}
