using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>Scope over tick rate, time scale and max physics steps; disposing restores them.</summary>
internal sealed class EngineSpeed
{
    /// <summary>
    /// Runs physics <paramref name="scale"/> times faster with the same step length: the tick rate is scaled, the
    /// time scale follows the tick rate actually reached, and a frame may run that many more physics steps.
    /// </summary>
    public IDisposable Apply(float scale)
    {
        var saved = new Restore(Engine.PhysicsTicksPerSecond, Engine.TimeScale, Engine.MaxPhysicsStepsPerFrame);
        int ticks = Math.Max(1, (int)MathF.Round(saved.Ticks * scale));
        Engine.PhysicsTicksPerSecond = ticks;
        Engine.TimeScale = (double)ticks / saved.Ticks;
        Engine.MaxPhysicsStepsPerFrame = Math.Max(saved.MaxSteps, (int)MathF.Ceiling(saved.MaxSteps * scale));
        return saved;
    }

    sealed record Restore(int Ticks, double TimeScale, int MaxSteps) : IDisposable
    {
        public void Dispose()
        {
            Engine.PhysicsTicksPerSecond = Ticks;
            Engine.TimeScale = TimeScale;
            Engine.MaxPhysicsStepsPerFrame = MaxSteps;
        }
    }
}

/// <summary>
/// The agents under the Academy's root, read from every live group (<see cref="AgentGroups.Live"/>, each group's
/// <see cref="IAgentGroup.Agents"/>) whatever language they are written in; tracks departures.
/// </summary>
internal sealed class AgentRegistry
{
    readonly List<IAgent> _agents = new();
    readonly List<IAgent> _arrived = new();
    readonly List<IAgent> _departed = new();
    readonly HashSet<IAgent> _known = new();
    readonly HashSet<IAgent> _seen = new();
    readonly List<IAgentGroup> _groups = new();

    /// <summary>Re-reads the agents under <paramref name="root"/>; fills <see cref="Arrived"/> and <see cref="Departed"/>.</summary>
    public void Scan(Node root)
    {
        _agents.Clear();
        _arrived.Clear();
        _departed.Clear();
        _seen.Clear();
        _groups.Clear();
        foreach (var group in AgentGroups.Live)
        {
            _groups.Add(group);
            foreach (var agent in group.Agents)
            {
                if (!GodotObject.IsInstanceValid(agent.Body) || !(agent.Body == root || root.IsAncestorOf(agent.Body))) continue;
                _agents.Add(agent);
                _seen.Add(agent);
                if (_known.Add(agent)) _arrived.Add(agent);
            }
        }
        foreach (var agent in _known)
            if (!_seen.Contains(agent)) _departed.Add(agent);
        foreach (var agent in _departed) _known.Remove(agent);
    }

    public IReadOnlyList<IAgent> Agents => _agents;
    /// <summary>Agents found by the last scan that the one before did not have.</summary>
    public IReadOnlyList<IAgent> Arrived => _arrived;
    /// <summary>Agents the scan before had and the last one did not.</summary>
    public IReadOnlyList<IAgent> Departed => _departed;
    /// <summary>The groups the last scan read.</summary>
    public IReadOnlyList<IAgentGroup> Groups => _groups;
}

/// <summary>A module and the setup its <see cref="RLAcademyModule.ConfigureRun"/> got.</summary>
internal sealed record ModuleRun(RLAcademyModule Module, RunSetup Setup);

/// <summary>The training agents of one behavior: what one session is built for.</summary>
internal sealed record BehaviorPlan(BehaviorRef Behavior, string Name, List<IAgent> Agents);

/// <summary>What the modules give one behavior's session.</summary>
internal sealed record SessionComponents(CurriculumDriver? Curriculum, IProgressRanking? Ranking,
    IReadOnlyList<(TrainingCallback Callback, string Label)> Callbacks, IReadOnlyList<StepTransform> Transforms);

/// <summary>What every session of a run shares; <paramref name="State"/> is written beside each checkpoint.</summary>
internal sealed record RunSettings(SeedSequence Seeds, long? TotalSteps, string? RunsFolder, RunState State);

/// <summary>
/// One <see cref="TrainingSession"/> per behavior (built for any number; the sample has one); the Ended policy. Two
/// different behavior resources with one name are <c>behavior.duplicate_name</c>. Each module's components (from
/// its <see cref="RunSetup"/>) go only into the sessions of that module's behaviors. Per tick it polls every session
/// through the run's <see cref="IUpdateRoute"/> (<see cref="LocalRoute"/>: update when ready, on the main thread, so
/// callbacks may touch the scene), never deciding locally how steps reach a trainer.
/// </summary>
internal sealed class SessionSet : IDisposable
{
    readonly List<TrainingSession> _sessions = new();
    readonly Dictionary<Resource, Built> _byBehavior = new();
    readonly IReadOnlyList<ModuleRun> _modules;
    readonly RunSettings _settings;
    readonly Func<Resource, string, TrainingCallback>? _academyCallback;

    public SessionSet(IUpdateRoute route, IReadOnlyList<ModuleRun> modules, RunSettings settings,
        Func<Resource, string, TrainingCallback>? academyCallback = null)
    {
        Route = route;
        _modules = modules;
        _settings = settings;
        _academyCallback = academyCallback;
    }

    public IReadOnlyList<TrainingSession> Sessions => _sessions;
    public IUpdateRoute Route { get; }

    /// <summary>
    /// The route of the run: the one module that answers <see cref="RLAcademyModule.CreateRoute"/>, else
    /// <see cref="LocalRoute"/>. Two answers are <c>training.exclusive_conflict</c> (the first is kept).
    /// </summary>
    public static IUpdateRoute ResolveRoute(IEnumerable<RLAcademyModule> modules, DiagnosticList diagnostics)
    {
        IUpdateRoute? route = null;
        string? by = null;
        foreach (var module in modules)
        {
            if (module.CreateRoute(diagnostics) is not { } answer) continue;
            if (route is null)
            {
                route = answer;
                by = module.Name;
            }
            else diagnostics.Error(CallbackList.ExclusiveConflict, module.Name,
                $"Both {by} and {module.Name} route the steps of each session; keep one of them.");
        }
        return route ?? new LocalRoute();
    }

    /// <summary>
    /// The training agents grouped by behavior resource, in first-seen order. A second resource with a name already
    /// taken is <c>behavior.duplicate_name</c> and gets no session.
    /// </summary>
    public static List<BehaviorPlan> Plan(IEnumerable<IAgent> agents, DiagnosticList diagnostics)
    {
        var plans = new List<BehaviorPlan>();
        var byName = new Dictionary<string, BehaviorPlan>();
        foreach (var agent in agents)
        {
            if (agent.Behavior is not { Mode: BehaviorMode.Train } behavior) continue;
            string name = behavior.Name;
            if (byName.TryGetValue(name, out var plan))
            {
                if (plan.Behavior.Resource == behavior.Resource) plan.Agents.Add(agent);
                else if (!plan.Agents.Contains(agent))
                    diagnostics.Error(RLContract.DiagnosticCodes.BehaviorDuplicateName, behavior.Resource.ResourcePath,
                        $"Behavior name '{name}' is also used by {plan.Behavior.Resource.ResourcePath}; give one of them its own name.");
                continue;
            }
            byName[name] = plan = new BehaviorPlan(behavior, name, new List<IAgent> { agent });
            plans.Add(plan);
        }
        return plans;
    }

    /// <summary>
    /// What the modules covering <paramref name="behavior"/> give its session. A component set by two of them is
    /// <c>training.exclusive_conflict</c> (the first is kept).
    /// </summary>
    public static SessionComponents ComponentsFor(Resource behavior, IReadOnlyList<ModuleRun> modules, DiagnosticList diagnostics)
    {
        CurriculumDriver? curriculum = null;
        IProgressRanking? ranking = null;
        string? curriculumBy = null, rankingBy = null;
        var callbacks = new List<(TrainingCallback, string)>();
        var transforms = new List<StepTransform>();
        foreach (var (module, setup) in modules)
        {
            if (!setup.Covers(behavior)) continue;
            Take(setup.Curriculum, ref curriculum, ref curriculumBy, module.Name, "drive the curriculum", diagnostics);
            Take(setup.Ranking, ref ranking, ref rankingBy, module.Name, "rank models", diagnostics);
            if (module.CreateCallback() is { } callback) callbacks.Add((callback, module.Name));
            if (module.CreateTransform() is { } transform) transforms.Add(transform);
        }
        return new SessionComponents(curriculum, ranking, callbacks, transforms);
    }

    /// <summary>Builds the sessions of plans not built yet and claims every planned agent for its session's sink.</summary>
    public void Build(IReadOnlyList<BehaviorPlan> plans, AgentStepper stepper, DiagnosticList diagnostics)
    {
        foreach (var plan in plans)
        {
            if (!_byBehavior.TryGetValue(plan.Behavior.Resource, out var built))
            {
                if (BuildSession(plan, diagnostics) is not { } session) continue;
                _byBehavior[plan.Behavior.Resource] = built = session;
            }
            foreach (var agent in plan.Agents) stepper.Claim(agent, built.Sink);
        }
    }

    /// <summary>Once per physics tick, after every agent ticked: the session's own poll (module messages, callbacks), then the route's.</summary>
    public void Poll()
    {
        foreach (var session in _sessions)
        {
            session.Poll();
            if (session.IsActive) Route.Poll(session);
        }
    }

    public void Finish(FinishReason reason)
    {
        foreach (var session in _sessions) session.Finish(reason);
    }

    public void Dispose()
    {
        foreach (var session in _sessions) session.Dispose();
        _sessions.Clear();
        _byBehavior.Clear();
    }

    Built? BuildSession(BehaviorPlan plan, DiagnosticList diagnostics)
    {
        var scoped = diagnostics.Under(plan.Name);
        if (plan.Behavior.Algorithm is not RLAlgorithmConfig algorithm)
        {
            scoped.Error(MissingAlgorithm, plan.Behavior.Resource.ResourcePath,
                $"Behavior '{plan.Name}' trains but has no algorithm; set its algorithm to a config (RLPpoConfig).");
            return null;
        }
        var factory = algorithm.ToCore(scoped);
        var components = ComponentsFor(plan.Behavior.Resource, _modules, scoped);
        if (scoped.HasErrors) return null;

        var first = plan.Agents[0];
        var context = new TrainerContext(first.Observation, first.Actions, _settings.Seeds.Spawn($"behavior/{plan.Name}"))
        {
            Behavior = plan.Name,
            Role = Route.Role,
            Transforms = components.Transforms,
            TotalSteps = _settings.TotalSteps,
        };
        var options = new SessionOptions
        {
            TotalSteps = _settings.TotalSteps,
            Folder = _settings.RunsFolder is { } runs ? RunFolder.Create(Path.Combine(runs, plan.Name, DateTime.Now.ToString("yyyyMMdd_HHmmss"))) : null,
            Curriculum = components.Curriculum,
            SaveCurriculum = false,
            Ranking = components.Ranking,
            Messages = Route.Messages,
        };
        var callbacks = new CallbackList(ErrorPolicy.Collect, scoped);
        foreach (var (callback, label) in components.Callbacks) callbacks.Add(callback, label);
        if (_academyCallback is not null)
            callbacks.Add(_academyCallback(plan.Behavior.Resource, options.Folder?.Path ?? ""), nameof(RLAcademy));
        if (options.Folder is { } folder) callbacks.Add(new RunStateCheckpoint(_settings.State, folder.Path), nameof(RunState));

        var session = new TrainingSession(context, factory, options, callbacks);
        session.Ended += ended => Route.Close(ended);
        _sessions.Add(session);
        Route.Open(session);
        session.Begin();
        var layout = first.Actions.ResolveHeads(HeadCaps.None, scoped).Layout;
        return new Built(session, new SessionSink(session, first.Observation, layout));
    }

    static void Take<T>(T? offered, ref T? kept, ref string? keptBy, string by, string what, DiagnosticList diagnostics)
        where T : class
    {
        if (offered is null) return;
        if (kept is null)
        {
            kept = offered;
            keptBy = by;
        }
        else diagnostics.Error(CallbackList.ExclusiveConflict, by, $"Both {keptBy} and {by} {what} for this behavior; keep one of them.");
    }

    static readonly DiagnosticCode MissingAlgorithm = new("behavior.no_algorithm");

    sealed record Built(TrainingSession Session, SessionSink Sink);
}

/// <summary>
/// The run-level state tree (<c>modules/&lt;name&gt;</c> children from <see cref="RunSetup.State"/>): written to
/// <c>RunFolder.RunState</c> whenever a session writes a checkpoint (an internal callback's <c>OnCheckpoint</c>),
/// loaded on resume after every module's <c>ConfigureRun</c>.
/// </summary>
internal sealed class RunState
{
    readonly Dictionary<RLAcademyModule, StateTree> _modules = new();
    StateTree? _moduleRoot;

    public StateTree Tree { get; } = new();

    /// <summary>The module's child <c>modules/&lt;module name&gt;</c>, made on first use.</summary>
    public StateTree ForModule(RLAcademyModule module)
    {
        if (_modules.TryGetValue(module, out var tree)) return tree;
        _moduleRoot ??= Tree.Child("modules");
        return _modules[module] = _moduleRoot.Child(StateNameOf(module.Name));
    }

    /// <summary>Writes the tree to <paramref name="path"/> through a temporary file, so a reader never sees half of it.</summary>
    public void Write(string path)
    {
        var writer = new StateWriter();
        Tree.Save(writer);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        File.WriteAllBytes(temporary, writer.ToBytes());
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>False when there is no file; a file that does not fit the tree is reported in <paramref name="diagnostics"/>.</summary>
    public bool TryLoad(string path, Diagnostics.DiagnosticList diagnostics)
    {
        if (!File.Exists(path)) return false;
        try
        {
            Tree.Load(StateReader.FromBytes(File.ReadAllBytes(path), diagnostics));
            return !diagnostics.HasErrors;
        }
        catch (DiagnosticException problem)
        {
            diagnostics.AddRange(problem.Diagnostics);
            return false;
        }
    }

    /// <summary>A node name as a state name: lowercase snake_case.</summary>
    internal static string StateNameOf(string nodeName)
    {
        var name = new System.Text.StringBuilder();
        foreach (char c in nodeName)
        {
            if (char.IsUpper(c) && name.Length > 0 && name[^1] != '_') name.Append('_');
            name.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
        }
        return name.Length > 0 ? name.ToString() : "module";
    }
}

/// <summary>Writes the run state beside every checkpoint a session writes.</summary>
internal sealed class RunStateCheckpoint(RunState state, string runFolder) : TrainingCallback
{
    public override void OnCheckpoint(int update, string path, TrainingContext ctx) =>
        state.Write(Path.Combine(runFolder, RunFolder.RunState));
}
