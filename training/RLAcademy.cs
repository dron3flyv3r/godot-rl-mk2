using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using GodotRL.Academy;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Seeding;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL;

/// <summary>
/// Trains the behaviors of the agents in its scene: one <c>TrainingSession</c> per behavior. Delegates to
/// <see cref="EngineSpeed"/>, <see cref="AgentRegistry"/>, <see cref="SessionSet"/> and <see cref="RunState"/>; runs
/// before game code (priority -1). On entering the tree (before any node's <c>_ready</c>) it asks each child
/// <see cref="RLAcademyModule.CreateRoute"/>, then calls each child's <see cref="RLAcademyModule.ConfigureRun"/> with
/// its own <see cref="RunSetup"/>; again with fresh setups after preflight.
/// </summary>
[GlobalClass]
public partial class RLAcademy : Node
{
    [Export(PropertyHint.Range, "1,100000000,1000")] public long TotalSteps { get; set; } = 1_000_000;
    [Export(PropertyHint.Range, "1,100,1")] public float TimeScale { get; set; } = 1f;
    [Export] public long Seed { get; set; }
    [Export(PropertyHint.Dir)] public string RunsFolder { get; set; } = "user://runs";

    /// <summary>The <c>RLBehavior</c> resource whose session finished update <paramref name="update"/>.</summary>
    [Signal] public delegate void UpdateFinishedEventHandler(Resource behavior, int update);
    [Signal] public delegate void TrainingFinishedEventHandler(Resource behavior, string runFolder);
    [Signal] public delegate void LessonChangedEventHandler(Resource behavior, int lesson);

    readonly EngineSpeed _speed = new();
    readonly AgentRegistry _registry = new();
    readonly RunState _runState = new();
    readonly DiagnosticList _diagnostics = new();
    readonly List<ModuleRun> _modules = new();
    int _reported;
    IDisposable? _speedScope;
    SessionSet? _sessions;
    ParamProviders? _providers;

    public RLAcademy() => ProcessPhysicsPriority = -1;

    /// <summary>A run folder whose run state (<c>RunFolder.RunState</c>) the modules resume from; set before entering the tree.</summary>
    internal string? ResumeFrom { get; set; }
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
        _speedScope = _speed.Apply(TimeScale);
        Stepper = new AgentStepper { Name = nameof(AgentStepper) };
        Stepper.Ticked += OnTicked;
        AddChild(Stepper);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Stepper is null || _sessions is null) return;
        _registry.Scan(GetParent() ?? this);
        foreach (var group in _registry.Groups)
        {
            Stepper.Drive(group);
            if (group is GdStepperProxy gd) gd.TakeOver();
        }
        foreach (var agent in _registry.Departed) Stepper.Release(agent);
        if (_registry.Arrived.Count > 0) _sessions.Build(SessionSet.Plan(_registry.Arrived, _diagnostics), Stepper, _diagnostics);
        Report();
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint()) return;
        _sessions?.Dispose();
        _sessions = null;
        _speedScope?.Dispose();
        _speedScope = null;
        _providers?.Remove();
        GdStepperProxy.Find()?.GiveBack();
        Engine.Singleton.RemoveMeta(RLContract.Meta.Seed);
        Engine.Singleton.RemoveMeta(RLContract.Meta.Role);
        _modules.Clear();
    }

    public void StopTraining() => _sessions?.Finish(new FinishReason(FinishKind.StoppedByUser, "stopped from the Academy", Name, nameof(RLAcademy)));

    public void RequestCheckpoint()
    {
        if (_sessions is null) return;
        foreach (var session in _sessions.Sessions)
            if (session.IsActive) session.Context.RequestCheckpoint();
    }

    public void SetTimeScale(float scale)
    {
        TimeScale = scale;
        if (_speedScope is null) return;
        _speedScope.Dispose();
        _speedScope = _speed.Apply(scale);
    }

    /// <summary>The route first (every module asked), then each module's <c>ConfigureRun</c>, then resumed state.</summary>
    void ConfigureRun()
    {
        if (_sessions is not null) return;
        var seeds = SeedSequence.Root(Seed);
        Engine.Singleton.SetMeta(RLContract.Meta.Seed, Seed);
        var modules = ModuleChildren();
        var route = SessionSet.ResolveRoute(modules, _diagnostics);
        Engine.Singleton.SetMeta(RLContract.Meta.Role, (int)route.Role);
        foreach (var module in modules)
        {
            var setup = new RunSetup(seeds, route, isPreflight: false, _diagnostics.Under(module.Name),
                [.. module.Behaviors], _runState.ForModule(module));
            _modules.Add(new ModuleRun(module, setup));
            module.ConfigureRun(setup);
        }
        if (ResumeFrom is { } folder) _runState.TryLoad(Path.Combine(folder, RunFolder.RunState), _diagnostics);
        _providers = new ParamProviders(_modules, _diagnostics);
        _providers.Install();
        string? runs = WritesNothing ? null : ProjectSettings.GlobalizePath(RunsFolder);
        _sessions = new SessionSet(route, _modules, new RunSettings(seeds, TotalSteps, runs, _runState),
            (behavior, runFolder) => new AcademySignals(this, behavior, runFolder));
        Report();
    }

    List<RLAcademyModule> ModuleChildren()
    {
        var modules = new List<RLAcademyModule>();
        foreach (var child in GetChildren())
            if (child is RLAcademyModule module) modules.Add(module);
        return modules;
    }

    void OnTicked() => _sessions?.Poll();

    void Report()
    {
        for (; _reported < _diagnostics.All.Count; _reported++) RLLog.Report(_diagnostics.All[_reported]);
    }
}
