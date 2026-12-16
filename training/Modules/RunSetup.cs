using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// Fills <paramref name="values"/> (field name → value) with one episode's parameters for <paramref name="agent"/>
/// and returns the rest of the draw. The Academy packs both under <c>RLContract.ParamDraw</c> keys for GDScript.
/// <paramref name="reset"/> tells which arena reset the episode begins after: agents with the same one are
/// siblings of one reset (a provider that draws per arena gives them one draw).
/// </summary>
public delegate ParamDraw ParamProvider(Node agent, ArenaReset reset, Godot.Collections.Dictionary values);

/// <summary>
/// The reset an episode begins after: the arena (an <c>RLEnvironment</c>'s instance id) and how many times it has
/// reset. An agent outside any arena is its own arena; its index is its episode count.
/// </summary>
public readonly record struct ArenaReset(ulong Arena, long Index);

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
    }

    /// <summary>The run's root sequence; a module spawns its own stream (<c>Seeds.Spawn("curriculum")</c>).</summary>
    public SeedSequence Seeds { get; }
    /// <summary>How this run's sessions update (asked of every module before any <c>ConfigureRun</c>).</summary>
    public IUpdateRoute Route { get; }
    /// <summary><c>Route.Role</c>.</summary>
    public ProcessRole Role => Route.Role;
    /// <summary>True for the preflight setup; the real run's setup follows.</summary>
    public bool IsPreflight { get; }
    public DiagnosticList Diagnostics { get; }
    /// <summary>The behaviors (<c>RLBehavior</c> resources) this setup's components apply to; empty = all.</summary>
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

    /// <summary>The provider registered here; null when none.</summary>
    internal ParamProvider? ParamProvider { get; private set; }

    /// <summary>
    /// The per-episode draw for agents of this setup's behaviors, in both languages. The Academy keeps one
    /// provider per behavior and stores a single dispatching Callable in Engine meta (<c>godot_rl_param_provider</c>),
    /// removed when the run ends (only if the slot still holds it).
    /// </summary>
    public void RegisterParamProvider(ParamProvider provider) => ParamProvider = provider;

    /// <summary>Whether this setup's components reach the sessions and agents of <paramref name="behavior"/>.</summary>
    internal bool Covers(Resource behavior)
    {
        if (Behaviors.Count == 0) return true;
        foreach (var covered in Behaviors)
            if (covered == behavior) return true;
        return false;
    }
}
