using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Observations;

namespace GodotRL;

/// <summary>
/// The observation spec a behavior's agents in a scene declare, for the editor's GDScript (the network viewer, the
/// Inspector's check), without running the scene. Loaded by its script path, as <see cref="ConfigInspection"/>.
/// </summary>
public partial class ObservationInspection : RefCounted
{
    /// <summary>
    /// {spec: the <c>observation_spec()</c> form (size, names, tensors), empty when there is none; problems: Array of
    /// <c>RLDiagnostic.from_dict</c> forms}, for the agents playing <paramref name="behavior"/> below <paramref name="root"/>
    /// (or in the play scene of the arena copies that train it, see <see cref="BehaviorScene"/>).
    /// </summary>
    public Godot.Collections.Dictionary Inspect(Node root, Resource behavior)
    {
        var diagnostics = new DiagnosticList();
        using var scene = BehaviorScene.Of(root, behavior);
        var spec = DeclaredObservations.ForBehavior(scene.Root, behavior, diagnostics);
        return new Godot.Collections.Dictionary
        {
            ["spec"] = spec is null ? new Godot.Collections.Dictionary() : ObservationSpecDictionary.Write(spec),
            ["problems"] = EditorProblems.Of(diagnostics),
        };
    }
}
