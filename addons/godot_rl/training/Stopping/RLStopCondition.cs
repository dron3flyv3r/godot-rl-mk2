using Godot;
using GodotRL.Distributed;
using GodotRL.Training;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// A node that ends training before Total Steps: a child of <c>RLAcademy</c>, or of a group
/// (<see cref="RLStopWhenAll"/>, <see cref="RLStopWhenAny"/>).
/// <para>Its condition is asked after every update and about once
/// a second; with several under the Academy, the first one met ends the session. The run's record names the node
/// ("stopped by StopAtGoal: reached reward 0.95 (target 0.9)"). A node that is not <see cref="Enabled"/> does nothing
/// and reports nothing, as if it were not there. Write your own in C# by extending this with
/// <see cref="ConfigureCondition"/> and <see cref="CreateCondition"/>; in GDScript, extend <c>RLStopRule</c> and set it
/// on an <see cref="RLStopByRule"/>.</para>
/// <para>A condition runs only where training happens: on the learner of a multi-process run, where a stop ends the
/// session like any other finish, and the learner then stops its workers. Workers never ask it.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLStopCondition : RLAcademyModule
{
    /// <summary>Untick to keep the node in the scene without using it, for example to train past a goal.</summary>
    [Export] public bool Enabled { get; set; } = true;

    protected internal sealed override ModulePlacement Placement => ModulePlacement.Training;

    /// <summary>Check your settings here before a run, and report what cannot work in <c>setup.Diagnostics</c>.</summary>
    protected virtual void ConfigureCondition(RunSetup setup) { }

    /// <summary>
    /// Return a new condition that says when to stop. Null when the settings are unusable.
    /// <para>Called once per session of the node's behaviors in each run (a preflight is a run of its own), only when
    /// <see cref="Enabled"/>.</para>
    /// </summary>
    protected internal abstract StopCondition? CreateCondition();

    protected internal sealed override void ConfigureRun(RunSetup setup)
    {
        if (Enabled) ConfigureCondition(setup);
    }

    protected internal sealed override TrainingCallback? CreateCallback() =>
        Enabled && CreateCondition() is { } condition ? new StopWhen(condition) : null;
}
