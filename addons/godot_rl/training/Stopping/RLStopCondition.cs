using Godot;
using GodotRL.Distributed;
using GodotRL.Training;
using GodotRL.Training.Stopping;

namespace GodotRL;

/// <summary>
/// An Academy module that ends training: a child of <c>RLAcademy</c>, or of a group of conditions
/// (<see cref="RLStopWhenAll"/>, <see cref="RLStopWhenAny"/>). Its condition is asked after every update and about once
/// a second; with several under the Academy, the first one met ends the session. The run's record names the node
/// ("stopped by StopAtGoal: reached reward 0.95 (target 0.9)"). A node that is not <see cref="Enabled"/> does nothing
/// and reports nothing, as if it were not there. Write your own in C# by extending this with
/// <see cref="ConfigureCondition"/> and <see cref="CreateCondition"/>; in GDScript, extend <c>RLStopRule</c> and set it
/// on an <see cref="RLStopByRule"/>.
/// <para>A condition runs only where training happens: on the learner of a multi-process run, where a stop ends the
/// session like any other finish, and the learner then stops its workers. Workers never ask it.</para>
/// </summary>
[GlobalClass]
public abstract partial class RLStopCondition : RLAcademyModule
{
    /// <summary>Off: the node does not stop training and its settings are not checked. On by default.</summary>
    [Export] public bool Enabled { get; set; } = true;

    protected internal sealed override ModulePlacement Placement => ModulePlacement.Training;

    /// <summary>Checks the node's settings for a run (only when <see cref="Enabled"/>); report what cannot work in <c>setup.Diagnostics</c>.</summary>
    protected virtual void ConfigureCondition(RunSetup setup) { }

    /// <summary>
    /// A fresh condition for one session: called once per session of the node's behaviors and once more for preflight,
    /// only when <see cref="Enabled"/>. Null when <see cref="ConfigureCondition"/> reported the settings as unusable.
    /// </summary>
    protected internal abstract StopCondition? CreateCondition();

    protected internal sealed override void ConfigureRun(RunSetup setup)
    {
        if (Enabled) ConfigureCondition(setup);
    }

    protected internal sealed override TrainingCallback? CreateCallback() =>
        Enabled && CreateCondition() is { } condition ? new StopWhen(condition) : null;
}
