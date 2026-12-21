using System;
using GodotRL.Keys;
using GodotRL.NN.Graphs;

namespace GodotRL.NN.Networks;

/// <summary>
/// Which stream (one trace of the body, with its own weights) computes a head: <see cref="Sharing.Shared"/> → one stream
/// <c>shared</c>; <see cref="Sharing.Separate"/> → <c>actor</c> and <c>critic</c>; <see cref="Sharing.PerHead"/> → <c>actor</c>
/// and one per critic head. A head with extra inputs (a Q head reads the action) always gets a stream of its own.
/// </summary>
public static class Streams
{
    public const string Shared = "shared";
    public const string Actor = "actor";
    public const string Critic = "critic";

    public static string Of(Head head, Sharing sharing)
    {
        ArgumentNullException.ThrowIfNull(head);
        return head.ExtraInputs.Count > 0 ? PluginHeads.NodeName(head)
            : sharing == Sharing.Shared ? Shared
            : head.Branch != BranchGroup.Critic ? Actor
            : sharing == Sharing.Separate ? Critic
            : PluginHeads.NodeName(head);
    }

    /// <summary>The branch group (optimizer) of a stream's body: shared for <c>shared</c>, else the group of the head that made it.</summary>
    public static BranchGroup BranchOf(string stream, Head head)
    {
        ArgumentNullException.ThrowIfNull(head);
        return stream == Shared ? BranchGroup.Shared : head.Branch;
    }
}
