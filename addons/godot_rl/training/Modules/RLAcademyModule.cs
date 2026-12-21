using Godot;
using GodotRL.Data;
using GodotRL.Distributed;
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
    /// Where this module runs in a multi-process run (<see cref="ModulePlacements.PresenceIn(ModulePlacement, IUpdateRoute)"/>):
    /// only where training happens (<see cref="ModulePlacement.Training"/>, the default), where steps are collected
    /// (<see cref="ModulePlacement.Scene"/>), or everywhere. A module absent from a process is neither configured nor asked
    /// for components there. A <c>Scene</c> module on a learner whose scene previews is configured (its parameter provider
    /// and synced watches keep the preview playing as the workers do), but <see cref="CreateCallback"/>,
    /// <see cref="CreateTransform"/> and the session components of its <see cref="RunSetup"/> do not join the learner's
    /// sessions. In one process every placement runs in full. May depend on the module's settings.
    /// </summary>
    protected internal virtual ModulePlacement Placement => ModulePlacement.Training;
    /// <summary>
    /// Once per run, before any <see cref="ConfigureRun"/>, asked of every module whatever its placement: the route every
    /// session's steps take. Null: no opinion. Two modules answering is <c>training.exclusive_conflict</c>; nobody
    /// answering means <see cref="LocalRoute"/>. <c>RLMultiProcess</c> answers here.
    /// </summary>
    protected internal virtual IUpdateRoute? CreateRoute(RouteSetup setup) => null;
    /// <summary>
    /// True for a module that may spread the run over processes (it answers <see cref="CreateRoute"/> with a route that
    /// starts other processes): a scene check with it in the Academy does not advise adding one.
    /// </summary>
    protected internal virtual bool SpreadsOverProcesses => false;
    /// <summary>
    /// Once per run before any session exists (in the Academy's enter-tree notification, so before any node's
    /// <c>_ready</c>), and once more with a fresh setup after preflight: reseed from <see cref="RunSetup.Seeds"/> there.
    /// </summary>
    protected internal virtual void ConfigureRun(RunSetup setup) { }
    /// <summary>
    /// Once per session of the module's behaviors, and once more for preflight, in a process its session parts join
    /// (<see cref="Placement"/>).
    /// </summary>
    protected internal virtual TrainingCallback? CreateCallback() => null;
    /// <summary>Once per session of the module's behaviors, in a process its session parts join (<see cref="Placement"/>).</summary>
    protected internal virtual StepTransform? CreateTransform() => null;

    /// <summary>
    /// Every module's exports as the Inspector shows them: enum values spelled out (<see cref="ConfigLeaves.SpellEnumNames"/>)
    /// and each <c>[ShownWhen]</c> export hidden while its setting holds another value (<see cref="ShownWhenRules"/>). A
    /// module that overrides this calls the base first.
    /// </summary>
    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        ConfigLeaves.SpellEnumNames(property);
        ShownWhenRules.Apply(this, property);
    }
}
