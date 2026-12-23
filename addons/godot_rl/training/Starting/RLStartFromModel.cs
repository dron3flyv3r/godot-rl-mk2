using Godot;

namespace GodotRL;

/// <summary>
/// Begins a new run with the skill of a trained model: a child of <c>RLAcademy</c>. Teach an agent to drive alone, then use
/// that model to start the run that teaches it to race.
/// <para>Observations and actions are matched by name, so the new agent may have more of them; the network must have the
/// same layers. A resumed run ignores this node. With <c>RLMultiProcess</c> it runs in the learner, whose weights the
/// workers get before they play.</para>
/// </summary>
[Tool]
[GlobalClass]
public partial class RLStartFromModel : RLAcademyModule
{
    /// <summary>The trained model the new run begins with.</summary>
    [Export(PropertyHint.ResourceType, "RLModel")] public Resource? Model { get; set; }

    /// <summary>
    /// How many updates train only the value estimate at the start. A model does not hold that estimate, and learning from a
    /// bad one could ruin what the agent can do. -1: as many as the algorithm needs (PPO and SAC 10, A2C 300). 0: everything
    /// trains at once.
    /// </summary>
    [Export(PropertyHint.Range, "-1,500,1,or_greater,suffix:updates")]
    public int WarmUpUpdates { get; set; } = -1;

    /// <summary>
    /// Makes the agent less sure of itself at the start, so it tries new things. Use it when the new task needs other
    /// actions than the old one. It does nothing with SAC, which sets how much it explores by itself.
    /// </summary>
    [Export] public bool ExploreAgain { get; set; }

    protected internal override void ConfigureRun(RunSetup setup) =>
        setup.Start = new StartModelFile(Model is { ResourcePath: { Length: > 0 } path } ? ProjectSettings.GlobalizePath(path) : "", Name)
        {
            WarmUpUpdates = WarmUpUpdates < 0 ? null : WarmUpUpdates,
            ExploreAgain = ExploreAgain,
        };
}
