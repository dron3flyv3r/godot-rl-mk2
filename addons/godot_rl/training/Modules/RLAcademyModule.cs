using Godot;
using GodotRL.Data;
using GodotRL.Distributed;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// A node you add under <c>RLAcademy</c> to add to training: a callback, a step transform, a curriculum, a ranking.
/// <para>It adds through public core objects: an update route, a callback, a step transform, and session components set up per run.
/// The curriculum node (<c>RLCurriculumLearning</c>) is a module outside the core.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLAcademyModule : Node
{
    /// <summary>
    /// The behaviors this module applies to; empty means all of them.
    /// <para>Matched by name (a training copy with the same name counts). The module's <see cref="RunSetup"/> is scoped to them.</para>
    /// </summary>
    [Export(PropertyHint.TypeString, "24/17:RLBehavior")]
    public Godot.Collections.Array<Resource> Behaviors { get; set; } = new();

    /// <summary>
    /// Where the module runs when training uses several processes.
    /// <para>See <see cref="ModulePlacements.PresenceIn(ModulePlacement, IUpdateRoute)"/>: only where training happens (<see cref="ModulePlacement.Training"/>, the default), where steps are collected
    /// (<see cref="ModulePlacement.Scene"/>), or everywhere. A module absent from a process is neither configured nor asked
    /// for components there. A <c>Scene</c> module on a learner whose scene previews is configured (its parameter provider
    /// and synced watches keep the preview playing as the workers do), but <see cref="CreateCallback"/>,
    /// <see cref="CreateTransform"/> and the session components of its <see cref="RunSetup"/> do not join the learner's
    /// sessions. In one process every placement runs in full. May depend on the module's settings.</para>
    /// </summary>
    protected internal virtual ModulePlacement Placement => ModulePlacement.Training;
    /// <summary>
    /// Decides how the sessions' updates are made; return null to leave it to others.
    /// <para>Asked once per run of every module, before any <see cref="ConfigureRun"/>, whatever its placement. Two modules answering
    /// is <c>training.exclusive_conflict</c>; nobody answering means <see cref="LocalRoute"/>. <c>RLMultiProcess</c> answers here.</para>
    /// </summary>
    protected internal virtual IUpdateRoute? CreateRoute(RouteSetup setup) => null;
    /// <summary>
    /// True for a module that may spread the run over processes, so a scene check does not advise adding one.
    /// <para>True for a module that may spread the run over processes (it answers <see cref="CreateRoute"/> with a route that
    /// starts other processes): a scene check with it in the Academy does not advise adding one.</para>
    /// </summary>
    protected internal virtual bool SpreadsOverProcesses => false;
    /// <summary>
    /// Sets up the run once, before any agent is ready: supply a curriculum, a ranking or a parameter provider.
    /// <para>Called once per run, in the Academy's enter-tree notification; a preflight is a run of its own. Make random streams here from <see cref="RunSetup.Seeds"/>.</para>
    /// </summary>
    protected internal virtual void ConfigureRun(RunSetup setup) { }
    /// <summary>
    /// Returns a callback for one training session, or null. Called for each behavior's session.
    /// <para>Once per behavior's session in each run (a preflight is a run of its own), in a process its session parts join (<see cref="Placement"/>).</para>
    /// </summary>
    protected internal virtual TrainingCallback? CreateCallback() => null;
    /// <summary>
    /// Returns a step transform for one training session, or null.
    /// <para>Once per session of the module's behaviors, in a process its session parts join (<see cref="Placement"/>).</para>
    /// </summary>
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
