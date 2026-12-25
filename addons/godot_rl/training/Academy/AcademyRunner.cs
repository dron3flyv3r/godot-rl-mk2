using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Seeding;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Academy;

/// <summary>
/// The C# engine of the GDScript Academy (<c>RLAcademy</c>, its parent): trains the behaviors of the agents under the
/// Academy's parent, one <c>TrainingSession</c> per behavior. Delegates to <see cref="EngineSpeed"/>,
/// <see cref="AgentRegistry"/>, <see cref="SessionSet"/> and <see cref="RunState"/>; runs before game code (priority
/// -1). Reads its settings from the Academy (<see cref="AcademyContract"/> property names) and treats the Academy's
/// <see cref="RLAcademyModule"/> children as its modules. On entering the tree (before any node's <c>_ready</c>) it
/// asks each module <see cref="RLAcademyModule.CreateRoute"/>, then calls each module's
/// <see cref="RLAcademyModule.ConfigureRun"/> with its own <see cref="RunSetup"/>.
/// <para>A launcher's request on the Academy (<see cref="LaunchSettings"/>) picks the mode: train (the default, also
/// without a launcher); preflight: every session runs as a preflight (the policy's untrained, random actions, no
/// run folder, problems collected) for the request's physics ticks, then finishes; or play: no session and no run
/// folder, the agents play their behaviors' own sources until stopped. <see cref="Status"/> reports the run
/// to GDScript (<see cref="RLContract.AcademyStatus"/>).</para>
/// </summary>
public partial class AcademyRunner : Node
{
    /// <summary>The <c>RLBehavior</c> resource whose session finished update <paramref name="update"/>; <paramref name="reward"/> is its recent episodes' mean.</summary>
    [Signal] public delegate void UpdateFinishedEventHandler(Resource behavior, int update, float reward);
    [Signal] public delegate void TrainingFinishedEventHandler(Resource behavior, string runFolder);
    [Signal] public delegate void LessonChangedEventHandler(Resource behavior, int lesson);

    static readonly DiagnosticCode CheckRunFailed = new("training.check_run_failed", Severity.Error,
        "A behavior's training stopped with an error during the scene check, so the real run would stop too.",
        "Read the message: it names the error. Fix that part; if it is none of yours, report it with the full message.");

    static readonly DiagnosticCode CheckpointNotCopied = new("checkpoint.not_copied", Severity.Error,
        "The long-term checkpoint could not be copied to a new run folder, so no run started.",
        "Read the message: it names the file. Check that the checkpoint still exists, and that the Runs Folder has free space and may be written to.");

    readonly AgentRegistry _registry = new();
    readonly RunState _runState = new();
    readonly DiagnosticList _diagnostics = new();
    readonly List<ModuleRun> _modules = new();
    readonly HashSet<IAgentGroup> _driven = new();
    readonly List<IAgentGroup> _gone = new();
    AcademySettings _settings = AcademySettings.Default;
    LaunchSettings _launch = LaunchSettings.Default;
    string? _runFolder;
    int _ticks;
    bool _preflightDone;
    bool _stopped;
    bool _scanned;
    bool _gameStopped;
    int _reported;
    EngineSpeed.Scope? _speedScope;
    SessionSet? _sessions;
    ParamProviders? _providers;
    TrainingAgentsCheck _trainingAgents = new(isSceneCheck: false);
    IUpdateRoute _route = new LocalRoute();

    public AcademyRunner() => ProcessPhysicsPriority = -1;

    /// <summary>
    /// The run folder (<c>&lt;runs&gt;/&lt;timestamp&gt;</c>) to resume: the modules' run state and every session's
    /// newest checkpoint (<c>&lt;run&gt;/&lt;behavior&gt;</c>). A long-term checkpoint
    /// (<see cref="LongTermFolder"/>) becomes a new run instead. Set before entering the tree.
    /// </summary>
    internal string? ResumeFrom { get; set; }
    /// <summary>The run and time a new run goes on from, for its run.json; empty: from the beginning.</summary>
    string _continuedFrom = "";
    /// <summary>Write no run folder (tests, quick headless runs).</summary>
    internal bool WritesNothing { get; set; }
    internal IReadOnlyList<ModuleRun> Modules => _modules;
    internal DiagnosticList Diagnostics => _diagnostics;
    internal SessionSet? Sessions => _sessions;
    internal AgentStepper? Stepper { get; private set; }

    public override void _Notification(int what)
    {
        if (what == NotificationEnterTree && !Engine.IsEditorHint()) ConfigureRun();
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint()) return;
        if (_route.Scene == SceneDrive.Idle) IdleTheGame();
        Stepper = new AgentStepper { Name = nameof(AgentStepper) };
        Stepper.Ticked += OnTicked;
        AddChild(Stepper);
    }

    /// <summary>
    /// Counts the tick and ends a preflight that ran its ticks; takes over every new agent group and builds sessions
    /// for new agents, only when an agent or group came or went. Where training happens, a scene whose agents still have
    /// no behavior that trains after a short wait is reported (<see cref="TrainingAgentsCheck"/>). An idle scene's groups
    /// are taken over but never driven, so their agents do not tick at all (not even on their own, at random). Once the
    /// route decided the process's exit code, the game stops (<see cref="StopTheGame"/>).
    /// </summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Stepper is null || _sessions is null) return;
        if (ExitCode is not null)
        {
            StopTheGame();
            return;
        }
        _ticks++;
        if (!_launch.BuildsSessions) return;
        if (_launch.CheckTicks is { } checkTicks && !_preflightDone && _ticks >= checkTicks) FinishPreflight();
        FollowTraining();
        bool changed = _registry.Scan(Root);
        _scanned = true;
        if (ReportsTraining)
        {
            _trainingAgents.Tick(_ticks, _registry.Agents, Academy, _diagnostics);
            Report();
        }
        if (!changed) return;
        foreach (var group in _registry.Groups)
            if (_driven.Add(group))
            {
                if (_route.Scene != SceneDrive.Idle) Stepper.Drive(group);
                group.TakeOver();
            }
        StopDrivingGone();
        foreach (var agent in _registry.Departed) Stepper.Release(agent);
        if (_registry.Arrived.Count > 0) _sessions.Build(SessionSet.Plan(_registry.Arrived, _diagnostics), Stepper, _diagnostics);
        else _sessions.CountClaimed();
        Report();
        FollowTraining();
    }

    /// <summary>The time scale is in force while a session trains; a game that only plays runs at its own speed.</summary>
    void FollowTraining()
    {
        bool trains = _sessions is { AnyActive: true };
        if (trains == _speedScope is not null) return;
        _speedScope?.Dispose();
        _speedScope = trains ? EngineSpeed.Apply(_settings.TimeScale) : null;
    }

    /// <summary>
    /// Ends every running session (<see cref="FinishKind.StoppedByUser"/>: model, checkpoint, run.json), then the route (a
    /// learner stops its workers and closes its listener), and restores the engine.
    /// </summary>
    public override void _ExitTree()
    {
        if (Engine.IsEditorHint()) return;
        _sessions?.Finish(new FinishReason(FinishKind.StoppedByUser, "the Academy left the tree", Name, nameof(AcademyRunner)));
        _sessions?.Dispose();
        _sessions = null;
        (_route as IDisposable)?.Dispose();
        _route = new LocalRoute();
        _speedScope?.Dispose();
        _speedScope = null;
        _providers?.Remove();
        CollectReleasedWrappers();
        foreach (var group in _driven) group.GiveBack();
        _driven.Clear();
        Engine.Singleton.RemoveMeta(RLContract.Meta.Seed);
        Engine.Singleton.RemoveMeta(RLContract.Meta.Role);
        _modules.Clear();
    }

    /// <summary>Ends every running session (model, checkpoint, run.json); the run is finished from now on, sessions or not.</summary>
    public void StopTraining()
    {
        _stopped = true;
        _sessions?.Finish(new FinishReason(FinishKind.StoppedByUser, "stopped from the Academy", Name, nameof(AcademyRunner)));
    }

    public void RequestCheckpoint()
    {
        if (_sessions is null) return;
        foreach (var session in _sessions.Sessions)
            if (session.IsActive) session.Context.RequestCheckpoint();
    }

    public void SetTimeScale(float scale)
    {
        _settings = _settings with { TimeScale = scale };
        _speedScope?.Change(scale);
    }

    /// <summary>
    /// A scene check once it ran its ticks; a launch that builds no sessions once stopped; training once stopped, once
    /// every session has ended, or, when the agents were scanned and no session could be built, once the run found an
    /// error (nothing will train). A route that decides its process's exit (a worker) finishes the run once it set the code.
    /// </summary>
    public bool IsFinished()
    {
        if (ExitCode is not null) return true;
        if (_launch.IsCheck) return _preflightDone;
        if (!_launch.BuildsSessions) return _stopped;
        return _stopped || (_sessions is { Sessions.Count: > 0 } sessions ? !sessions.AnyActive : _scanned && ErrorCount(_diagnostics) > 0);
    }

    /// <summary>The run as GDScript reads it (<see cref="RLContract.AcademyStatusKeys"/>): mode, ticks, sessions, problems.</summary>
    public Godot.Collections.Dictionary Status() =>
        StatusWriter.Academy(_launch, _ticks, IsFinished(), _settings.TimeScale, _runFolder, _sessions?.Reported ?? [], _diagnostics, ExitCode);

    /// <summary>Who plays the side with this instance id now (<see cref="SidePlayerInfo.Keys"/>).</summary>
    public Godot.Collections.Dictionary PlayerOf(long side) => (_sessions?.SelfPlay?.PlayerOf(side) ?? default).ToGodot();

    /// <summary>The code the process exits with, when its route decides it (<see cref="IProcessExit"/>); null otherwise.</summary>
    internal int? ExitCode => (_route as IProcessExit)?.ExitCode;

    /// <summary>The Academy (the parent): its parent's subtree holds the agents it trains.</summary>
    Node Academy => GetParent() ?? this;
    Node Root => Academy.GetParent() ?? Academy;

    /// <summary>
    /// The route first (every module asked), then the <c>ConfigureRun</c> of each module present in this process (its
    /// <see cref="ModulePlacements.PresenceIn(ModulePlacement, IUpdateRoute)"/>), then resumed state. A worker or calibration
    /// trial runs with the seed its learner gave it, so its game and its sampling differ from every other's.
    /// </summary>
    void ConfigureRun()
    {
        if (_sessions is not null) return;
        _launch = LaunchSettings.Read(Academy, _diagnostics);
        _trainingAgents = new TrainingAgentsCheck(_launch.IsCheck);
        _settings = AcademySettings.Read(Academy);
        if (_launch.TimeScale is { } timeScale) _settings = _settings with { TimeScale = timeScale };
        if (_launch.TotalSteps is { } totalSteps) _settings = _settings with { TotalSteps = totalSteps };
        if (_launch.RunsFolder is { } runsFolder) _settings = _settings with { RunsFolder = runsFolder };
        if (_launch.WritesRun) ResumeFrom ??= _launch.ResumeFrom;
        if (ResumeFrom is { } saved && LongTermFolder.RunOf(saved) is { } earlier && !TryNewRunFrom(saved, earlier))
        {
            _stopped = true;
            Report();
            return;
        }
        var routeSetup = new RouteSetup(_diagnostics, _launch.Mode, _launch.IsCheck, SceneOf(), _launch.WorkerArgs, _launch.Workers,
            _launch.Recalibrate);
        _settings = _settings with { Seed = routeSetup.Worker?.Seed ?? SeedOfRun() };
        _runState.Seed = _settings.Seed;
        var seeds = SeedSequence.Root(_settings.Seed);
        Engine.Singleton.SetMeta(RLContract.Meta.Seed, _settings.Seed);
        var modules = ModuleChildren();
        var route = _route = SessionSet.ResolveRoute(modules, routeSetup);
        Engine.Singleton.SetMeta(RLContract.Meta.Role, (int)route.Role);
        foreach (var module in modules)
        {
            var presence = module.Placement.PresenceIn(route);
            if (presence == ModulePresence.Absent) continue;
            var setup = new RunSetup(seeds, route, _launch.IsCheck, _diagnostics.Under(module.Name),
                [.. module.Behaviors], _runState.ForModule(module));
            int errors = ErrorCount(_diagnostics);
            module.ConfigureRun(setup);
            _modules.Add(new ModuleRun(module, setup)
            {
                Failed = ErrorCount(_diagnostics) > errors,
                JoinsSessions = presence == ModulePresence.Full,
            });
        }
        if (ResumeFrom is { } folder) _runState.TryLoad(Path.Combine(folder, RunFolder.RunState), _diagnostics);
        _providers = new ParamProviders(_modules, _diagnostics);
        _providers.Install();
        _sessions = new SessionSet(route, _modules, RunSettingsFor(seeds),
            JoinsLearner ? null : (behavior, runFolder) => new AcademySignals(this, behavior, runFolder));
        Report();
    }

    /// <summary>A resumed run's own seed (the Academy's when its run state holds none), else the one the Academy asks for.</summary>
    long SeedOfRun()
    {
        long? resumed = ResumeFrom is { } folder ? RunState.SeedIn(Path.Combine(folder, RunFolder.RunState)) : null;
        return resumed ?? RunSeed.Resolve(_settings.Seed);
    }

    /// <summary>Named after the time; a second later while a run has that name.</summary>
    string NewRunFolder()
    {
        string runs = ProjectSettings.GlobalizePath(_settings.RunsFolder);
        for (var time = DateTime.Now; ; time = time.AddSeconds(1))
        {
            string run = runs.PathJoin(time.ToString("yyyyMMdd_HHmmss"));
            if (!Directory.Exists(run)) return run;
        }
    }

    /// <summary>Resumes a new run that starts as a copy of the long-term checkpoint <paramref name="saved"/> of the run <paramref name="earlier"/>.</summary>
    bool TryNewRunFrom(string saved, string earlier)
    {
        try
        {
            ResumeFrom = LongTermFolder.CopyToNew(saved, NewRunFolder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _diagnostics.Error(CheckpointNotCopied, Name, e.Message);
            return false;
        }
        var trained = LongTermFolder.TrainedAt(saved)!.Value;
        _continuedFrom = $"{Path.GetFileName(earlier)} at {(int)trained.TotalHours}:{trained:mm\\:ss}";
        return true;
    }

    RunSettings RunSettingsFor(SeedSequence seeds)
    {
        _runFolder = WritesNothing || !_launch.WritesRun ? null
            : ResumeFrom ?? NewRunFolder();
        return new RunSettings(seeds, JoinsLearner ? null : _settings.TotalSteps, _runFolder, ResumeFrom is not null, _runState,
            _settings.ProgressEpisodes, _settings.PrintProgress, _launch.IsCheck, _settings.Seed, _launch.RunName ?? "", SceneOf(),
            _settings.DefaultAlgorithm, _settings.CheckpointEvery, _settings.KeepCheckpoints, _settings.LongTermEvery, _continuedFrom);
    }

    /// <summary>
    /// A worker or calibration trial: it runs until its learner stops it, never on a step budget of its own, and its
    /// sessions raise none of the Academy's signals (the learner's report the training).
    /// </summary>
    bool JoinsLearner => _route.Role.JoinsLearner();

    /// <summary>The process reports on the run's training (one process, a learner), not each of its workers again.</summary>
    bool ReportsTraining => _route.Role.Trains();

    /// <summary>The launched scene, else the scene the Academy was saved in (its own or its owner's file).</summary>
    string SceneOf()
    {
        if (_launch.Scene.Length > 0) return _launch.Scene;
        if (Academy.SceneFilePath.Length > 0) return Academy.SceneFilePath;
        return Academy.Owner?.SceneFilePath ?? "";
    }

    /// <summary>
    /// The preflight ran its ticks: a scene with no agent that trains is reported if the wait had not ended yet, then every
    /// session ends (failed when the run found an error), nothing is written.
    /// </summary>
    void FinishPreflight()
    {
        _preflightDone = true;
        if (ReportsTraining) _trainingAgents.Check(_ticks, _registry.Agents, Academy, _diagnostics);
        foreach (var session in _sessions!.Sessions)
            if (session.Finished is { Kind: FinishKind.Failed or FinishKind.Diverged } failed && ErrorCount(_diagnostics) == 0)
                _diagnostics.Error(CheckRunFailed, session.Behavior, failed.Detail);
        var kind = ErrorCount(_diagnostics) > 0 ? FinishKind.PreflightFailed : FinishKind.Completed;
        _sessions!.Finish(new FinishReason(kind, $"the preflight ran its {_launch.CheckTicks} ticks", Name, nameof(AcademyRunner)));
        Report();
    }

    /// <summary>
    /// A process whose run is over for its route (a worker or calibration trial that the learner stopped) quits within a
    /// few frames: until then nothing of its game moves and the stepper no longer ticks, so the agents of its ended
    /// sessions do not go on acting on their own (at random, in TRAIN mode).
    /// </summary>
    void StopTheGame()
    {
        if (_gameStopped) return;
        _gameStopped = true;
        IdleTheGame();
        Stepper!.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>
    /// A headless learner's scene: every node of the launched scene stops processing (bodies leave the physics world)
    /// except the Academy, its runner and its modules, so no agent ticks and nothing is simulated; the sessions still
    /// train on the workers' steps. Nodes outside the scene (the launcher, its link to the editor, autoloads) go on.
    /// </summary>
    void IdleTheGame()
    {
        foreach (var child in Academy.GetChildren())
            if (child != this && child is not RLAcademyModule) child.ProcessMode = ProcessModeEnum.Disabled;
        var scene = Academy.Owner ?? Academy;
        for (Node path = Academy; path != scene && path.GetParent() is { } parent; path = parent)
            foreach (var sibling in parent.GetChildren())
                if (sibling != path) sibling.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>
    /// Runs the C# garbage collector and its finalizers to the end once the run is torn down. The process usually quits
    /// next; a finalizer of a Godot object's C# wrapper (a config's default optimizer and schedule, made in C#) that runs
    /// while Godot shuts its C# runtime down is reported as a leaked reference or a fatal error. Short-lived processes,
    /// calibration trials above all, hit that otherwise.
    /// </summary>
    static void CollectReleasedWrappers()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    List<RLAcademyModule> ModuleChildren()
    {
        var modules = new List<RLAcademyModule>();
        foreach (var child in Academy.GetChildren())
            if (child is RLAcademyModule module) modules.Add(module);
        return modules;
    }

    /// <summary>Stops ticking the groups that are no longer live (a GDScript stepper that was freed).</summary>
    void StopDrivingGone()
    {
        _gone.Clear();
        foreach (var group in _driven)
            if (!Contains(_registry.Groups, group)) _gone.Add(group);
        foreach (var group in _gone)
        {
            _driven.Remove(group);
            Stepper!.StopDriving(group);
        }
    }

    static int ErrorCount(DiagnosticList diagnostics)
    {
        int count = 0;
        foreach (var d in diagnostics.All)
            if (d.Severity == Severity.Error) count++;
        return count;
    }

    static bool Contains(IReadOnlyList<IAgentGroup> groups, IAgentGroup group)
    {
        foreach (var live in groups)
            if (live == group) return true;
        return false;
    }

    void OnTicked()
    {
        _sessions?.Poll();
        Report();
    }

    void Report()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }
}
