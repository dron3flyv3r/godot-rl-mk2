using System.Collections.Generic;
using Godot;

namespace GodotRL.Bridge;

/// <summary>
/// The agents of a scene that play a behavior, found without running the scene (in the editor they are placeholders).
/// A behavior's identity is its name: an arena copy trains a copy of the play behavior under the same name.
/// </summary>
internal static class BehaviorAgents
{
    /// <summary>The agents below <paramref name="root"/> (included) that play <paramref name="behavior"/> or a behavior of its name, in tree order.</summary>
    public static IEnumerable<Node> Below(Node root, Resource behavior)
    {
        if (root.HasMethod(RLContract.Agent.Core) && IsBehavior(root.Get(RLContract.Sensor.Declaration.AgentBehavior), behavior)) yield return root;
        foreach (var child in root.GetChildren())
            foreach (var agent in Below(child, behavior))
                yield return agent;
    }

    /// <summary>Whether <paramref name="value"/> holds <paramref name="behavior"/> or a behavior of its name.</summary>
    public static bool IsBehavior(Variant value, Resource behavior) =>
        value.AsGodotObject() is Resource played && (played == behavior || new BehaviorRef(played).Name == new BehaviorRef(behavior).Name);

    /// <summary>The agent's path from the scene's root, for a diagnostic.</summary>
    public static string PathOf(Node agent, Node root) => agent == root ? agent.Name : $"{root.Name}/{root.GetPathTo(agent)}";
}
