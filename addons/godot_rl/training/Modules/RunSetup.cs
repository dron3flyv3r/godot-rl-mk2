using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Sync;
using GodotRL.Seeding;
using GodotRL.SelfPlay;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// What a module gets in <c>ConfigureRun</c>: the run's seeds and problems list, and the places to hand in what it supplies.
/// <para>Each module gets its own setup, scoped to its <see cref="Behaviors"/>: its components reach only the sessions of those behaviors, and its
/// provider answers only their agents (others get <see cref="ParamDraw.None"/>). Each component has one answer per behavior: two
/// modules setting it for one behavior is <c>training.exclusive_conflict</c>.</para>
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

    /// <summary>The run's root seeds; spawn your own stream (<c>Seeds.Spawn("curriculum")</c>).</summary>
    public SeedSequence Seeds { get; }
    /// <summary>
    /// How this run's sessions update.
    /// <para>How this run's sessions update (asked of every module before any <c>ConfigureRun</c>).</para>
    /// </summary>
    public IUpdateRoute Route { get; }
    /// <summary>What this process is: the only one, a learner or a worker.</summary>
    public ProcessRole Role => Route.Role;
    /// <summary>
    /// Values decided where training happens and read where the scene runs.
    /// <para><c>Route.Synced</c>. They change only at a version boundary, so every step is taken under one known set of values.</para>
    /// </summary>
    public SyncedValues Synced => Route.Synced;
    /// <summary>True in the setup of a scene check's short trial run.</summary>
    public bool IsPreflight { get; }
    /// <summary>Report problems here; an error keeps the module's behaviors from training.</summary>
    public DiagnosticList Diagnostics { get; }
    /// <summary>
    /// The behaviors this setup applies to; empty means all of them.
    /// <para><c>RLBehavior</c> resources, matched by name: a training copy of one is covered too.</para>
    /// </summary>
    public IReadOnlyList<Resource> Behaviors { get; }
    /// <summary>
    /// The module's own saved state: register parts here to keep them in checkpoints.
    /// <para>The child <c>modules/&lt;module name&gt;</c> of the run's state tree, saved once per checkpoint (<c>RunFolder.RunState</c>) and loaded on resume
    /// after every <c>ConfigureRun</c>.</para>
    /// </summary>
    public StateTree State { get; }

    /// <summary>
    /// The curriculum of this setup's behaviors.
    /// <para>Goes into <c>SessionOptions.Curriculum</c> with <c>SaveCurriculum = false</c>; register the driver in <see cref="State"/> so it is saved once.</para>
    /// </summary>
    public CurriculumDriver? Curriculum { get; set; }
    /// <summary>How the best model is chosen for this setup's behaviors.</summary>
    public IProgressRanking? Ranking { get; set; }
    /// <summary>
    /// How this setup's behaviors are evaluated; null: progress comes from training episodes.
    /// <para>How this setup's behaviors' sessions evaluate (<c>SessionOptions.EvaluateEvery</c>, <c>EvaluationEpisodes</c> and
    /// <c>Evaluation</c>); null: progress comes from training episodes.</para>
    /// </summary>
    public EvaluationPlan? Evaluation { get; set; }

    /// <summary>
    /// The trained model this setup's behaviors begin with; null: they begin untrained.
    /// <para>Read only by a session that starts a new run: one that resumes goes on from its checkpoint, whether the file still exists or not.</para>
    /// </summary>
    public StartModelFile? Start { get; set; }

    /// <summary>
    /// How this setup's behaviors play against themselves; null: every side plays the newest policy.
    /// <para>One module per run may set it. It must be set in every process (<see cref="ModulePlacement.Everywhere"/>): the opponents are chosen
    /// where training happens and played where the scene runs.</para>
    /// </summary>
    public SelfPlayPlan? SelfPlay { get; set; }
    /// <summary>How a self-play run turns match results into ratings; null: Elo with its default settings. One module per run may set it.</summary>
    public RatingSystem? Rating { get; set; }

    /// <summary>The provider registered here; null when none.</summary>
    internal ParamProvider? ParamProvider { get; private set; }

    /// <summary>
    /// Gives the game's parameters for each new episode of this setup's agents, in GDScript and C#.
    /// <para>The Academy keeps one provider per behavior and stores a single dispatching Callable in Engine meta (<c>godot_rl_param_provider</c>),
    /// removed when the run ends (only if the slot still holds it).</para>
    /// </summary>
    public void RegisterParamProvider(ParamProvider provider) => ParamProvider = provider;

    /// <summary>
    /// As above, drawing from a value published where training happens (<c>Synced.Publish</c>).
    /// <para>Until the first value arrives its agents draw <see cref="ParamDraw.None"/>. Register it from a module placed where the scene runs
    /// (<c>Scene</c> or <c>Everywhere</c>).</para>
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
