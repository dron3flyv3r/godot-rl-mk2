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
    public static ObservationSpec? ForBehavior(Node root, Resource behavior, DiagnosticList diagnostics) =>
        DeclarationForBehavior(root, behavior, diagnostics)?.Spec;

    /// <summary>
    /// As <see cref="ForBehavior(Node, Resource, DiagnosticList)"/>, the first agent's whole declaration: the spec every
    /// agent of the behavior declares and where the first agent's keys come from.
    /// </summary>
    internal static DeclaredObservation? DeclarationForBehavior(Node root, Resource behavior, DiagnosticList diagnostics)
    {
        DeclaredObservation? spec = null;
        Node? first = null;
        foreach (var agent in BehaviorAgents.Below(root, behavior))
        {
            var declared = DeclaredObservation.Of(agent);
            var unknowns = ObservationCheck.Unknowns(declared);
            foreach (string problem in unknowns) diagnostics.Error(ObservationCheck.Undeclared, BehaviorAgents.PathOf(agent, root), $"Agent '{agent.Name}' {problem}.");
            if (unknowns.Count > 0) return null;
            if (spec is null)
            {
                spec = declared;
                first = agent;
            }
            else if (!SameInputs(spec.Spec, declared.Spec))
            {
                diagnostics.Error(RLContract.DiagnosticCodes.AgentShapeDiffers, BehaviorAgents.PathOf(agent, root),
                    $"Agent '{agent.Name}' declares {declared.Spec.TotalSize} values; '{first!.Name}' of the same behavior declares {spec.Spec.TotalSize}.");
                return null;
            }
        }
        return spec;
    }

    /// <summary>The same inputs and sizes; value names may come in another order (the declaration's order is the scripts').</summary>
    static bool SameInputs(ObservationSpec a, ObservationSpec b) =>
        ObservationCheck.Compare(DeclaredObservation.Exactly(a), b).Count == 0;
}
