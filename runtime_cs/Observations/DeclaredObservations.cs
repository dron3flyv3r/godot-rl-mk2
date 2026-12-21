using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;

namespace GodotRL.Observations;

/// <summary>
/// The observation spec of a behavior from a scene's agents, without running the scene: what the network viewer and the
/// Inspector trace the behavior's network from. Works in the editor, where the scene's game scripts do not run (see
/// <c>runtime/io/runnable_scripts.gd</c>). A run checks that its agents write the same (<see cref="ObservationCheck"/>).
/// </summary>
public static class DeclaredObservations
{
    /// <summary>
    /// The spec the agents playing <paramref name="behavior"/> in <paramref name="scene"/> declare; null when no agent
    /// plays it or they cannot be read. Instantiates the scene and frees it again.
    /// </summary>
    public static ObservationSpec? ForBehavior(PackedScene scene, Resource behavior, DiagnosticList diagnostics)
    {
        var root = scene.Instantiate();
        try
        {
            return ForBehavior(root, behavior, diagnostics);
        }
        finally
        {
            root.Free();
        }
    }

    /// <summary>
    /// The spec the agents playing <paramref name="behavior"/> (or a behavior of its name) below <paramref name="root"/> (included) declare; null when no
    /// agent plays it, an agent's sensors or scripts cannot be read (<c>observation.undeclared</c>), or two agents declare
    /// different specs (<c>agent.shape_differs</c>).
    /// </summary>
    public static ObservationSpec? ForBehavior(Node root, Resource behavior, DiagnosticList diagnostics)
    {
        ObservationSpec? spec = null;
        Node? first = null;
        foreach (var agent in AgentsOf(root, behavior))
        {
            var declared = DeclaredObservation.Of(agent);
            var unknowns = ObservationCheck.Unknowns(declared);
            foreach (string problem in unknowns) diagnostics.Error(ObservationCheck.Undeclared, PathOf(agent, root), $"Agent '{agent.Name}' {problem}.");
            if (unknowns.Count > 0) return null;
            if (spec is null)
            {
                spec = declared.Spec;
                first = agent;
            }
            else if (!SameInputs(spec, declared.Spec))
            {
                diagnostics.Error(RLContract.DiagnosticCodes.AgentShapeDiffers, PathOf(agent, root),
                    $"Agent '{agent.Name}' declares {declared.Spec.TotalSize} values; '{first!.Name}' of the same behavior declares {spec.TotalSize}.");
                return null;
            }
        }
        return spec;
    }

    static IEnumerable<Node> AgentsOf(Node node, Resource behavior)
    {
        if (node.HasMethod(RLContract.Agent.Core) && Plays(node, behavior)) yield return node;
        foreach (var child in node.GetChildren())
            foreach (var agent in AgentsOf(child, behavior))
                yield return agent;
    }

    /// <summary>The same resource, or one with its name (a behavior's identity is its name: an arena copy trains a copy of it).</summary>
    static bool Plays(Node agent, Resource behavior) =>
        agent.Get(RLContract.Sensor.Declaration.AgentBehavior).AsGodotObject() is Resource played
        && (played == behavior || new BehaviorRef(played).Name == new BehaviorRef(behavior).Name);

    /// <summary>The same inputs and sizes; value names may come in another order (the declaration's order is the scripts').</summary>
    static bool SameInputs(ObservationSpec a, ObservationSpec b) =>
        ObservationCheck.Compare(DeclaredObservation.Exactly(a), b).Count == 0;

    static string PathOf(Node agent, Node root) => agent == root ? agent.Name : $"{root.Name}/{root.GetPathTo(agent)}";
}
