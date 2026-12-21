using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// What one <see cref="RLAcademyModule.ConfigureRun"/> call gets: the run's seeds, route and diagnostics, the
/// module's own state, and the session components the module may supply. Each module gets its own setup, scoped to
/// its <see cref="Behaviors"/>: its components reach only the sessions of those behaviors, and its provider answers
/// only their agents (others get <see cref="ParamDraw.None"/>). Each component has one answer per behavior: two
/// modules setting it for one behavior is <c>training.exclusive_conflict</c>.
/// </summary>
public sealed class RunSetup
{
    internal RunSetup(SeedSequence seeds, IUpdateRoute route, bool isPreflight, DiagnosticList diagnostics,
        IReadOnlyList<Resource> behaviors, StateTree state)
    {
        Seeds = seeds;
        Route = route;
        IsPreflight = isPreflight;
        Diagnostics = diagnostics;
        Behaviors = behaviors;
        State = state;
        foreach (var behavior in behaviors)
            if (behavior is not null) _names.Add(new BehaviorRef(behavior).Name);
    }

    readonly HashSet<string> _names = new();

    /// <summary>The run's root sequence; a module spawns its own stream (<c>Seeds.Spawn("curriculum")</c>).</summary>
    public SeedSequence Seeds { get; }
    /// <summary>How this run's sessions update (asked of every module before any <c>ConfigureRun</c>).</summary>
    public IUpdateRoute Route { get; }
    /// <summary><c>Route.Role</c>.</summary>
    public ProcessRole Role => Route.Role;
    /// <summary>
    /// <c>Route.Synced</c>: publish values where training happens, watch them where the scene runs. They change only at a
    /// version boundary, so every step is taken under one known set of values.
    /// </summary>
    public SyncedValues Synced => Route.Synced;
    /// <summary>True for the preflight setup; the real run's setup follows.</summary>
    public bool IsPreflight { get; }
    public DiagnosticList Diagnostics { get; }
    /// <summary>
    /// The behaviors (<c>RLBehavior</c> resources) this setup's components apply to, by name: a training copy of one
    /// (another resource with its name) is covered too. Empty = all.
    /// </summary>
    public IReadOnlyList<Resource> Behaviors { get; }
    /// <summary>
    /// The module's own checkpointed state: the child <c>modules/&lt;module name&gt;</c> of the run's state tree, saved
    /// once per checkpoint (<c>RunFolder.RunState</c>) and loaded on resume after every <c>ConfigureRun</c>. Register
    /// parts here (a curriculum driver).
    /// </summary>
    public StateTree State { get; }

    /// <summary>
    /// Goes into <c>SessionOptions.Curriculum</c> of this setup's behaviors' sessions, with
    /// <c>SaveCurriculum = false</c>; register the driver in <see cref="State"/> so it is saved once.
    /// </summary>
    public CurriculumDriver? Curriculum { get; set; }
    /// <summary>Goes into <c>SessionOptions.Ranking</c> of this setup's behaviors' sessions.</summary>
    public IProgressRanking? Ranking { get; set; }
    /// <summary>
    /// How this setup's behaviors' sessions evaluate (<c>SessionOptions.EvaluateEvery</c>, <c>EvaluationEpisodes</c> and
    /// <c>Evaluation</c>); null: progress comes from training episodes.
    /// </summary>
    public EvaluationPlan? Evaluation { get; set; }

    /// <summary>The provider registered here; null when none.</summary>
    internal ParamProvider? ParamProvider { get; private set; }

    /// <summary>
    /// The per-episode draw for agents of this setup's behaviors, in both languages. The Academy keeps one
    /// provider per behavior and stores a single dispatching Callable in Engine meta (<c>godot_rl_param_provider</c>),
    /// removed when the run ends (only if the slot still holds it).
    /// </summary>
    public void RegisterParamProvider(ParamProvider provider) => ParamProvider = provider;

    /// <summary>
    /// A provider that draws from a value decided where training happens: <paramref name="decidedBy"/>'s value as of the
    /// last version boundary (published with <c>Synced.Publish</c>). Until the first value arrives its agents draw
    /// <see cref="ParamDraw.None"/>. Register it from a module placed where the scene runs (<c>Scene</c> or <c>Everywhere</c>).
    /// </summary>
    public void RegisterParamProvider<T>(SyncedKey<T> decidedBy, SyncedParamProvider<T> provider)
    {
        ArgumentNullException.ThrowIfNull(decidedBy);
        ArgumentNullException.ThrowIfNull(provider);
        var synced = Synced;
        RegisterParamProvider((agent, reset, values) =>
            synced.TryGet(decidedBy, out var decided) ? provider(decided, agent, reset, values) : ParamDraw.None);
    }

    /// <summary>Whether this setup's components reach the sessions and agents of the behavior named <paramref name="behavior"/>.</summary>
    internal bool Covers(string behavior) => Behaviors.Count == 0 || _names.Contains(behavior);
}
