using Godot;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// A child of <c>RLAcademy</c> that adds to training through public core objects: an update route, a callback, a
/// step transform, and session components set up per run (a curriculum driver, a ranking, a parameter provider).
/// The curriculum node (<c>RLCurriculumLearning</c>) is the first module outside the core.
/// </summary>
[GlobalClass]
public abstract partial class RLAcademyModule : Node
{
    /// <summary>
    /// The behaviors this module applies to, by name (a training copy with the same name counts); empty = all. Its
    /// <see cref="RunSetup"/> is scoped to them.
    /// </summary>
    [Export(PropertyHint.TypeString, "24/17:RLBehavior")]
    public Godot.Collections.Array<Resource> Behaviors { get; set; } = new();

    /// <summary>
    /// Once per run, before any <see cref="ConfigureRun"/>: the route every session's steps take. Null: no opinion.
    /// Two modules answering is <c>training.exclusive_conflict</c>; nobody answering means <see cref="LocalRoute"/>.
    /// The distributed feature's launcher module answers here.
    /// </summary>
    protected internal virtual IUpdateRoute? CreateRoute(DiagnosticList diagnostics) => null;
    /// <summary>
    /// Once per run before any session exists (in the Academy's enter-tree notification, so before any node's
    /// <c>_ready</c>), and once more with a fresh setup after preflight: reseed from <see cref="RunSetup.Seeds"/> there.
    /// </summary>
    protected internal virtual void ConfigureRun(RunSetup setup) { }
    /// <summary>Once per session of the module's behaviors, and once more for preflight.</summary>
    protected internal virtual TrainingCallback? CreateCallback() => null;
    /// <summary>Once per session of the module's behaviors.</summary>
    protected internal virtual StepTransform? CreateTransform() => null;
}
