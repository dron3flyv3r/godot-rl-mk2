using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GodotRL.Bridge;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Distributed.Evaluation;
using GodotRL.Matches;
using GodotRL.Models.Starting;
using GodotRL.MultiProcess.Calibration;
using GodotRL.SelfPlay;
using GodotRL.Training;
using GodotRL.Training.Callbacks;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>
/// One <see cref="TrainingSession"/> per behavior (built for any number; the sample has one), each writing to
/// <c>&lt;run&gt;/&lt;behavior name&gt;/</c> (resumed from its newest checkpoint when the run resumes). Two different
/// behavior resources with one name are <c>behavior.duplicate_name</c>. Each module's components (from its
/// <see cref="RunSetup"/>) go only into the sessions of that module's behaviors. Per tick it polls every session
/// through the run's <see cref="IUpdateRoute"/> (<see cref="LocalRoute"/>: update when ready, on the main thread, so
/// callbacks may touch the scene), never deciding locally how steps reach a trainer.
/// <para>When a session ends, its agents leave the stepper and play on locally: the model the session wrote
/// (<see cref="RunFolder.Model"/>), or their behavior's own source when it wrote none or failed.</para>
/// </summary>
internal sealed class SessionSet : IDisposable
{
    readonly List<TrainingSession> _sessions = new();
    readonly Dictionary<Resource, Built> _byBehavior = new();
    readonly IReadOnlyList<ModuleRun> _modules;
    readonly RunSettings _settings;
    readonly Func<Resource, string, TrainingCallback>? _academyCallback;
    readonly Dictionary<ulong, TrainingSession> _partnerIn = new();
    readonly List<IAgent> _ending = new();
    readonly List<IAgent> _claimed = new();
    public static readonly DiagnosticCode BadName = new("behavior.bad_name", Severity.Error,
        "A behavior's name has a character that a folder or file name cannot have, so its run could not be saved and found again.",
        "Give the behavior a Behavior Name without / \\ : * ? \" < > |");
    static readonly char[] BadInNames = ['/', '\\', ':', '*', '?', '"', '<', '>', '|'];

    readonly List<(TrainingSession Session, SessionEvaluation? Evaluation)> _starting = new();
    readonly PreflightTiming? _timing;
    EvaluationRequests? _evaluations;
    LongTermCheckpoints? _longTerm;
    SelfPlayRun? _selfPlay;
    MatchRecorder? _matches;
    TeamPlan? _teams;
    AgentStepper? _stepper;
    DiagnosticList? _diagnostics;

    public SessionSet(IUpdateRoute route, IReadOnlyList<ModuleRun> modules, RunSettings settings,
        Func<Resource, string, TrainingCallback>? academyCallback = null)
    {
        Route = route;
        _modules = modules;
        _settings = settings;
        _academyCallback = academyCallback;
        _timing = settings.Preflight && route.Role == ProcessRole.Local && !Spreads(modules) ? new PreflightTiming() : null;
    }

    public IReadOnlyList<TrainingSession> Sessions => _sessions;
    public IUpdateRoute Route { get; }
    /// <summary>Null in a run without self-play.</summary>
    public SelfPlayRun? SelfPlay => _selfPlay;

    /// <summary>Every session built so far, one per behavior, in build order: what the status reports.</summary>
    public IEnumerable<TrainingSession> Reported
    {
        get
        {
            foreach (var built in _byBehavior.Values) yield return built.Session;
        }
    }

    public bool AnyActive
    {
        get
        {
            foreach (var session in _sessions)
                if (session.IsActive) return true;
            return false;
        }
    }

    /// <summary>
    /// The route of the run: the one module that answers <see cref="RLAcademyModule.CreateRoute"/>, else
    /// <see cref="LocalRoute"/>. Two answers are <c>training.exclusive_conflict</c> (the first is kept).
    /// </summary>
    public static IUpdateRoute ResolveRoute(IEnumerable<RLAcademyModule> modules, RouteSetup setup)
    {
        var diagnostics = setup.Diagnostics;
        IUpdateRoute? route = null;
        string? by = null;
        foreach (var module in modules)
        {
            if (module.CreateRoute(setup) is not { } answer) continue;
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
    /// taken is <c>behavior.duplicate_name</c> and one whose name cannot be a folder's is <c>behavior.bad_name</c>; neither gets a session.
    /// </summary>
    public static List<BehaviorPlan> Plan(IEnumerable<IAgent> agents, DiagnosticList diagnostics)
    {
        var plans = new List<BehaviorPlan>();
        var byName = new Dictionary<string, BehaviorPlan>();
        var reported = new HashSet<string>();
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
            if (name.IndexOfAny(BadInNames) >= 0)
            {
                if (reported.Add(name)) diagnostics.Error(BadName, behavior.Resource.ResourcePath, $"Behavior name '{name}' cannot be the name of a folder.");
                continue;
            }
            byName[name] = plan = new BehaviorPlan(behavior, name, new List<IAgent> { agent });
            plans.Add(plan);
        }
        return plans;
    }

    /// <summary>
    /// What the modules covering the behavior named <paramref name="behavior"/> give its session. Only modules whose session
    /// parts join this process's sessions count (<see cref="ModuleRun.JoinsSessions"/>: not a <c>Scene</c> module on a
    /// learner). A component set by two of them is <c>training.exclusive_conflict</c> (the first is kept); a covering module
    /// whose setup failed is <c>training.module_failed</c>.
    /// </summary>
    public static SessionComponents ComponentsFor(string behavior, IReadOnlyList<ModuleRun> modules, DiagnosticList diagnostics)
    {
        CurriculumDriver? curriculum = null;
        IProgressRanking? ranking = null;
        EvaluationPlan? evaluation = null;
        StartModelFile? start = null;
        string? curriculumBy = null, rankingBy = null, evaluationBy = null, startBy = null;
        var callbacks = new List<(TrainingCallback, string)>();
        var transforms = new List<StepTransform>();
        foreach (var run in modules)
        {
            var (module, setup) = run;
            if (!run.JoinsSessions || !setup.Covers(behavior)) continue;
            if (run.Failed)
                diagnostics.Error(ModuleFailed, module.Name,
                    $"{module.Name} could not be set up (see its errors); behavior '{behavior}' does not train without it.");
            Take(setup.Curriculum, ref curriculum, ref curriculumBy, module.Name, "drive the curriculum", diagnostics);
            Take(setup.Ranking, ref ranking, ref rankingBy, module.Name, "rank models", diagnostics);
            Take(setup.Evaluation, ref evaluation, ref evaluationBy, module.Name, "evaluate", diagnostics);
            Take(setup.Start, ref start, ref startBy, module.Name, "pick the model to start from", diagnostics);
            if (module.CreateCallback() is { } callback) callbacks.Add((callback, module.Name));
            if (module.CreateTransform() is { } transform) transforms.Add(transform);
        }
        return new SessionComponents(curriculum, ranking, callbacks, transforms) { Evaluation = evaluation, Start = start };
    }

    /// <summary>Builds the sessions of plans not built yet and claims every planned agent for its session's sink.</summary>
    /// <remarks>An agent of a session that already ended is not claimed: it plays that session's model locally.</remarks>
    public void Build(IReadOnlyList<BehaviorPlan> plans, AgentStepper stepper, DiagnosticList diagnostics)
    {
        _stepper = stepper;
        _diagnostics = diagnostics;
        _teams ??= TeamPlan.Of(plans);
        stepper.Teams = _teams.Board;
        _selfPlay ??= SelfPlayRun.Of(_modules, Route, _settings, diagnostics);
        _selfPlay?.Add(plans);
        _matches ??= new MatchRecorder(stepper, Route, _settings.State.Matches, _selfPlay, () => _evaluations);
        _matches.Know(plans);
        stepper.Matches = _matches;
        foreach (var plan in plans)
            if (!_byBehavior.ContainsKey(plan.Behavior.Resource) && BuildSession(plan, diagnostics) is { } session)
                _byBehavior[plan.Behavior.Resource] = session;
        if (!CountsClaimed) LinkPartners(plans);
        StartBuilt();
        foreach (var plan in plans)
        {
            if (!_byBehavior.TryGetValue(plan.Behavior.Resource, out var built)) continue;
            if (!built.Session.IsActive) PlayEndedModel(built, plan.Agents);
            else if (built.Sink is not null)
                foreach (var agent in plan.Agents) stepper.Claim(agent, built.Sink);
        }
        CountClaimed();
    }

    /// <summary>Behaviors whose agents share an environment end together (<see cref="TrainingSession.EndTogetherWith"/>); a worker's learner decides that.</summary>
    void LinkPartners(IReadOnlyList<BehaviorPlan> plans)
    {
        foreach (var plan in plans)
        {
            if (!_byBehavior.TryGetValue(plan.Behavior.Resource, out var built)) continue;
            foreach (var agent in plan.Agents)
            {
                if (RL.EnvironmentOf(agent.Body) is not { } environment) continue;
                if (_partnerIn.TryGetValue(environment.GetInstanceId(), out var partner)) built.Session.EndTogetherWith(partner);
                _partnerIn[environment.GetInstanceId()] = built.Session;
            }
        }
    }

    /// <summary>
    /// On a worker or calibration trial, each session's trainer counts the agents its scene claimed (its active agents'
    /// total), so the step floor and the first fragments are sized before any agent decided. After agents came or went.
    /// </summary>
    public void CountClaimed()
    {
        if (!CountsClaimed || _stepper is null) return;
        foreach (var built in _byBehavior.Values)
        {
            if (built.Sink is null || built.Session.Trainer?.Get<ActiveAgents>() is not { } active) continue;
            _claimed.Clear();
            _stepper.AgentsOf(built.Sink, _claimed);
            active.Total = _claimed.Count;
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
        if (_diagnostics is not null) _timing?.Report(_diagnostics);
        Route.Finishing(reason);
        foreach (var session in _sessions) session.Finish(reason);
    }

    public void Dispose()
    {
        foreach (var session in _sessions)
        {
            session.Dispose();
            (session.Options.Evaluation as IDisposable)?.Dispose();
        }
        _sessions.Clear();
        if (_stepper is not null && GodotObject.IsInstanceValid(_stepper)) (_stepper.Teams, _stepper.Matches) = (null, null);
        _matches?.Dispose();
        _matches = null;
        _selfPlay?.Dispose();
        _selfPlay = null;
        _evaluations?.Dispose();
        _evaluations = null;
        _byBehavior.Clear();
    }

    Built? BuildSession(BehaviorPlan plan, DiagnosticList diagnostics)
    {
        var scoped = diagnostics.Under(plan.Name);
        if (plan.Behavior.AlgorithmIgnored)
            scoped.Warn(AlgorithmIgnored, plan.Behavior.Resource.ResourcePath,
                $"Behavior '{plan.Name}' has an algorithm but does not override the Academy's default algorithm, so its own config is not used; turn on override algorithm.");
        if (plan.Behavior.AlgorithmOr(_settings.DefaultAlgorithm) is not RLAlgorithmConfig algorithm)
        {
            scoped.Error(RLContract.DiagnosticCodes.BehaviorNoAlgorithm, plan.Behavior.Resource.ResourcePath,
                $"Behavior '{plan.Name}' trains but has no algorithm; set the Academy's default algorithm, or turn on the behavior's override algorithm and set a config (RLPpoConfig).");
            return null;
        }
        var problems = new DiagnosticList();
        var factory = algorithm.ToCore(problems);
        var components = ComponentsFor(plan.Name, _modules, problems);
        var network = Networks.BehaviorNetwork.SourceOf(plan.Behavior.Network, problems);
        var folder = _settings.RunFolder is { } run ? FolderOf(run.PathJoin(plan.Name)) : null;
        var start = folder is { IsResumed: true } ? null : components.Start?.Read(problems);
        scoped.AddRange(problems);
        if (_selfPlay?.Failed == true) return null;
        if (problems.HasErrors || !Observations.ObservationCheck.Passes(plan.Agents, scoped)) return null;

        var first = plan.Agents[0];
        var context = new TrainerContext(first.Observation, first.Actions, _settings.Seeds.Spawn($"behavior/{plan.Name}"))
        {
            Behavior = plan.Name,
            Role = Route.Role,
            Transforms = components.Transforms,
            Network = network,
            TotalSteps = _settings.TotalSteps,
            Conditions = BehaviorConditions.Of(plan, scoped),
            Start = start,
            Team = _teams?.SpecFor(plan.Name),
        };
        var options = new SessionOptions
        {
            TotalSteps = _settings.TotalSteps,
            ProgressEpisodes = _settings.ProgressEpisodes,
            Folder = folder,
            KeepCheckpoints = _settings.KeepCheckpoints,
            Curriculum = components.Curriculum,
            SaveCurriculum = false,
            Ranking = components.Ranking,
            Rating = _selfPlay?.RatingOf(plan.Name),
            Messages = Route.Messages,
            UpdateRunner = Route.CreateUpdateRunner(),
        };
        var evaluation = SessionEvaluation.Of(_selfPlay is null ? components.Evaluation : _selfPlay.EvaluationOf(plan.Name, components.Evaluation, scoped));
        if (evaluation is not null) options = evaluation.Into(options);
        var description = new RunDescription(plan.Name)
        {
            RunName = _settings.RunName,
            From = _settings.From,
            Scene = _settings.Scene,
            Seed = _settings.Seed,
            Algorithm = factory as AlgorithmConfig,
        };
        var progress = new RunProgress();
        var callbacks = new CallbackList(ErrorPolicy.Collect, scoped);
        callbacks.Add(description, nameof(RunDescription));
        callbacks.Add(progress, nameof(RunProgress));
        foreach (var (callback, label) in components.Callbacks) callbacks.Add(callback, label);
        if (Route.Role.Trains())
        {
            callbacks.Add(new EpisodesEndCheck(progress, scoped), nameof(EpisodesEndCheck));
            callbacks.Add(new RunMatches(_settings.State.Matches), nameof(RunMatches));
        }
        if (_selfPlay?.Section() is { } opponents) callbacks.Add(opponents, nameof(RunSelfPlay));
        if (_selfPlay?.CallbackFor(plan.Name) is { } selfPlay) callbacks.Add(selfPlay, nameof(RLSelfPlay));
        if (_settings.PrintProgress) callbacks.Add(new ConsoleProgress(), nameof(ConsoleProgress));
        if (_academyCallback is not null)
            callbacks.Add(_academyCallback(plan.Behavior.Resource, options.Folder?.Path ?? ""), nameof(AcademyRunner));
        if (_settings.RunFolder is { } runFolder && options.Folder is not null)
        {
            callbacks.Add(new RunStateCheckpoint(_settings.State, runFolder), nameof(RunState));
            if (_settings.CheckpointEvery is { } interval) callbacks.Add(new CheckpointInterval(interval), nameof(CheckpointInterval));
            if (_settings.LongTermEvery is { } longTerm)
                callbacks.Add(new LongTermInterval(longTerm, _longTerm ??= new LongTermCheckpoints(runFolder, _settings.State.Write), plan.Name), nameof(LongTermInterval));
        }

        var session = new TrainingSession(context, factory, options, callbacks);
        var built = new Built(session, session.Trainer is not null ? SinkFor(session, plan.Name, first.Observation) : null, Route);
        session.Ended += ended =>
        {
            Route.Close(ended);
            PlayOn(built);
        };
        _sessions.Add(session);
        if (session.State == SessionState.Failed)
        {
            ReportFailedStart(session.Finished, scoped, plan.Name);
            return built;
        }
        if (session.Trainer?.Get<ModelStart>() is { } started)
            foreach (var note in started.Report) scoped.Add(note);
        if (CountsClaimed && session.Trainer?.Get<ActiveAgents>() is { } active) active.Total = plan.Agents.Count;
        _starting.Add((session, evaluation));
        return built;
    }

    /// <summary>
    /// Opens every new session on the route before any begins: one that ends as it begins (a checkpoint that does not fit)
    /// is then never taken for the run's last.
    /// </summary>
    void StartBuilt()
    {
        foreach (var (session, evaluation) in _starting)
        {
            Route.Open(session);
            evaluation?.Fill(session, Route);
        }
        foreach (var (session, _) in _starting)
        {
            if (_settings.Preflight) session.BeginPreflight();
            else session.Begin();
        }
        _starting.Clear();
    }

    /// <summary>
    /// Where the behavior's agents send their steps, by what this process's scene does: into the session (collect), to an
    /// inference-only preview of the newest weights, or nowhere (idle: the agents are not ticked or claimed). Where the
    /// scene collects, its sinks also play the evaluations asked of this process (one queue per process).
    /// </summary>
    IAgentSink? SinkFor(TrainingSession session, string behavior, Observations.ObservationSpec observation) => Route.Scene switch
    {
        SceneDrive.Collect => Wrapped(session, Timed(new SessionSink(session, observation, Route, _evaluations ??= new EvaluationRequests(Route.Messages), _teams?.SeatOf(behavior), _selfPlay?.CastingFor(behavior)))),
        SceneDrive.Preview => new PreviewSink(session, observation),
        _ => null,
    };

    bool CountsClaimed => Route.Role.JoinsLearner();

    /// <summary>A run with a module that spreads it over processes needs no advice to add one.</summary>
    static bool Spreads(IReadOnlyList<ModuleRun> modules)
    {
        foreach (var run in modules)
            if (run.Module.SpreadsOverProcesses) return true;
        return false;
    }

    /// <summary>The route's own sink around the session's, when it has one (<see cref="IAgentSinkWrapper"/>).</summary>
    IAgentSink Wrapped(TrainingSession session, IAgentSink sink) =>
        Route is IAgentSinkWrapper wrapper && _stepper is { } stepper ? wrapper.Wrap(session, sink, stepper) : sink;

    /// <summary>A scene check times its sink's decisions (<see cref="PreflightTiming"/>); a run does not.</summary>
    IAgentSink Timed(IAgentSink sink) => _timing?.Wrap(sink) ?? sink;

    /// <summary>A resumed run's behavior folder resumes from its newest checkpoint; a new one (or one without checkpoints) starts afresh.</summary>
    RunFolder FolderOf(string path) =>
        _settings.Resumes && Directory.Exists(Path.Combine(path, RunFolder.Checkpoints)) ? RunFolder.Resume(path) : RunFolder.Create(path);

    /// <summary>The ended session's agents leave the stepper and play its model (or their behavior's own source).</summary>
    void PlayOn(Built built)
    {
        if (_stepper is null || built.Sink is null) return;
        _ending.Clear();
        _stepper.AgentsOf(built.Sink, _ending);
        if (_ending.Count == 0) return;
        PlayEndedModel(built, _ending);
        foreach (var agent in _ending) _stepper.Release(agent);
    }

    /// <summary>Agents of an ended session play the model it wrote; without one they keep their behavior's own source.</summary>
    void PlayEndedModel(Built built, IReadOnlyList<IAgent> agents)
    {
        _selfPlay?.Ended(built.Session.Behavior);
        _matches?.Ended(built.Session.Behavior);
        if (Route.HandleOf(built.Session) is { } handle) _evaluations?.Ended(handle);
        if (built.EndedModel is not { } model) return;
        foreach (var agent in agents) agent.PlayModel(model);
    }

    /// <summary>
    /// The model of an ended session, as an <c>RLModel</c>; null when it has none or failed. A worker writes no files, so a
    /// behavior that ended while its run goes on plays the last policy the learner sent.
    /// </summary>
    static Resource? ModelOf(TrainingSession session, IUpdateRoute route)
    {
        if (session.Finished?.Status == RunStatus.Failed) return null;
        var models = GD.Load<Script>(AcademyContract.ModelScript);
        if (session.Options.Folder is { } folder)
        {
            string path = folder.Of(RunFolder.Model);
            return File.Exists(path) ? models.Call(AcademyContract.ModelLoadFile, path).AsGodotObject() as Resource : null;
        }
        if (route is not WorkerRoute { ExitCode: null } || session.CurrentModel() is not { } last) return null;
        return models.Call(AcademyContract.ModelFromBytes, last.ToBytes()).AsGodotObject() as Resource;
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

    internal static readonly DiagnosticCode AlgorithmIgnored = new("behavior.algorithm_ignored", Severity.Warning,
        "The behavior has an Algorithm set, but Override Algorithm is off, so the Academy's Default Algorithm is used instead.",
        "Turn on the behavior's Override Algorithm to use its own algorithm, or clear its Algorithm.");
    /// <summary>The problems that stopped the session under their own codes (a trace error names its file and line); else <see cref="SessionNotStarted"/>.</summary>
    static void ReportFailedStart(FinishReason? finished, DiagnosticList scoped, string behavior)
    {
        if (finished is { Problems.Count: > 0 })
            foreach (var problem in finished.Problems) scoped.Add(problem);
        else scoped.Error(SessionNotStarted, behavior, finished?.Describe() ?? "the session failed at its start");
    }

    internal static readonly DiagnosticCode SessionNotStarted = new("training.session_not_started", Severity.Error,
        "A behavior's training session could not start (for example its algorithm cannot train the agent's actions), so nothing trains.",
        "Read the reason in the message: pick an algorithm that supports the agent's actions (SAC trains continuous actions only), or fix the setting it names.");
    internal static readonly DiagnosticCode ModuleFailed = new("training.module_failed", Severity.Error,
        "An Academy module (for example a curriculum) could not be set up, so its behavior does not train.",
        "Fix the module's own errors, listed just before this one, then train again.");

    /// <summary>A behavior's session and its sink (none when the session could not build a trainer).</summary>
    sealed record Built(TrainingSession Session, IAgentSink? Sink, IUpdateRoute Route)
    {
        Resource? _endedModel;
        bool _endedModelLoaded;

        /// <summary>The ended session's model, made once; null when it has none or failed.</summary>
        public Resource? EndedModel
        {
            get
            {
                if (_endedModelLoaded) return _endedModel;
                _endedModelLoaded = true;
                return _endedModel = ModelOf(Session, Route);
            }
        }
    }
}
