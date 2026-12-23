using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// The scene whose agents declare what a behavior observes and does, for the editor: the edited scene when its agents
/// play the behavior, else the play scene of an arena copies node that trains it (a training scene built from arena
/// copies holds no agents of its own). A play scene is instantiated without entering the tree and freed on dispose.
/// </summary>
internal sealed class BehaviorScene : IDisposable
{
    readonly Node? _instantiated;

    BehaviorScene(Node root, Node? instantiated)
    {
        Root = root;
        _instantiated = instantiated;
    }

    /// <summary>The root to look for the behavior's agents below.</summary>
    public Node Root { get; }

    public static BehaviorScene Of(Node edited, Resource behavior)
    {
        if (BehaviorAgents.Below(edited, behavior).Any()) return new BehaviorScene(edited, null);
        foreach (var copies in ArenaCopiesBelow(edited))
            if (copies.Call(RLContract.ArenaCopies.TrainedBehaviors).AsGodotArray().Any(trained => BehaviorAgents.IsBehavior(trained, behavior))
                && copies.Get(RLContract.ArenaCopies.Scene).AsGodotObject() is PackedScene play)
            {
                var root = play.Instantiate();
                return new BehaviorScene(root, root);
            }
        return new BehaviorScene(edited, null);
    }

    public void Dispose() => _instantiated?.Free();

    static IEnumerable<Node> ArenaCopiesBelow(Node node)
    {
        if (node.HasMethod(RLContract.ArenaCopies.Protocol)) yield return node;
        foreach (var child in node.GetChildren())
            foreach (var copies in ArenaCopiesBelow(child))
                yield return copies;
    }
}
