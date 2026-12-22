using System;
using Godot;
using GodotRL.Academy;
using GodotRL.Bridge;
using GodotRL.Config;
using GodotRL.Data;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Status;
using GodotRL.Distributed.Sync;
using GodotRL.Training;
using GodotRL.MultiProcess;
using GodotRL.MultiProcess.Integration;
using GodotRL.MultiProcess.Launcher;

namespace GodotRL;

/// <summary>
/// Trains on several cores: add it under <c>RLAcademy</c>, and extra headless copies of the game (workers) collect the
/// steps while one process (the learner) trains.
/// <para>A child of <c>RLAcademy</c> that answers <c>CreateRoute</c>. The process that trains and previews is the learner (a
/// window, or headless); headless workers run the game and send it steps. With the node, a scene check still runs in one
/// process, and a worker or calibration trial process (started by the learner) joins the learner it names. The Train menu's
/// Workers pick replaces the node's own layout for one launch (one process, a number of workers, recalibrate). Without the
/// node a run is one process.</para>
/// <para>A scene whose sensors read rendered pixels (<c>[RequiresRendering]</c>) asks the launcher for rendering workers;
/// a launcher that cannot start them reports <c>multiprocess.needs_rendering</c> and the run stays in one process. A
/// resumed run that spreads another way than the run it resumes is marked not reproducible.</para>
/// </summary>
[Tool]
[GlobalClass]
public partial class RLMultiProcess : RLAcademyModule
{
    /// <summary>A worker connected to the run, the first time or after it was started again.</summary>
    [Signal] public delegate void WorkerJoinedEventHandler(int id);
    /// <summary>A worker stopped: it is being started again, or was given up after too many restarts. The reason says which.</summary>
    [Signal] public delegate void WorkerLostEventHandler(int id, string reason);

    /// <summary>The learner's layout in the node's run state (<see cref="LearnerLayoutState"/>).</summary>
    const string LayoutState = "layout";

    RLLayoutChoice _workers;
    RLLayoutChoice _copiesPerWorker;
    Learner? _learner;
    LearnerStatus? _status;
    PreviewPauseGate? _gate;
    WorkerWatch? _watch;

    /// <summary>How many workers: Auto (the default) measures your machine and picks, Fixed uses Worker Count.</summary>
    [Export]
    public RLLayoutChoice Workers
    {
        get => _workers;
        set
        {
            _workers = value;
            ConfigLeaves.RefreshInspector(this);
        }
    }

    /// <summary>The number of workers when Workers is Fixed.</summary>
    [Export(PropertyHint.Range, "1,256,1,or_greater")]
    [ShownWhen(nameof(Workers), RLLayoutChoice.Fixed)]
    public int WorkerCount { get; set; } = 4;

    /// <summary>How many copies of the game each worker runs: Auto (the default) measures and picks, Fixed uses Copy Count. A scene without an <c>RLArenaCopies</c> has one.</summary>
    [Export]
    public RLLayoutChoice CopiesPerWorker
    {
        get => _copiesPerWorker;
        set
        {
            _copiesPerWorker = value;
            ConfigLeaves.RefreshInspector(this);
        }
    }

    /// <summary>Copies per worker when Copies Per Worker is Fixed. Workers use it in place of the Copies of <c>RLArenaCopies</c>.</summary>
    [Export(PropertyHint.Range, "1,256,1,or_greater")]
    [ShownWhen(nameof(CopiesPerWorker), RLLayoutChoice.Fixed)]
    public int CopyCount { get; set; } = 1;

    /// <summary>
    /// How workers and the learner take turns. Empty chooses by the algorithm: PPO and A2C wait for each other in rounds,
    /// SAC streams steps.
    /// <para>A set strategy is used for the behaviors it serves (synchronous rollouts: every behavior, so an off-policy one
    /// repeats exactly too; streamed steps: off-policy ones); the others keep their algorithm's.</para>
    /// </summary>
    [Export] public RLSyncStrategy? Sync { get; set; }

    /// <summary>How often a worker that stops is started again before it is given up.</summary>
    [Export(PropertyHint.Range, "0,20,1,or_greater")]
    public int Restarts { get; set; } = 3;

    /// <summary>What the game window does while an update runs: Keep Running goes on playing with the previous policy, Pause freezes it. Without a window it does nothing.</summary>
    [Export] public RLPreviewDuringUpdate PreviewDuringUpdate { get; set; } = RLPreviewDuringUpdate.KeepRunning;

    /// <summary>Lets Auto use so many agents that each update gets bigger than Steps Per Update. Each agent gives at least the algorithm's step floor to an update.</summary>
    [Export] public bool AllowLargerUpdates { get; set; }

    /// <summary>How the learner and its workers talk. Empty is TCP inside this machine, on a free port.</summary>
    [ExportGroup("Advanced")]
    [Export] public RLTransport? Transport { get; set; }

    /// <summary>How workers are started. Empty starts headless Godot processes on this machine.</summary>
    [Export] public RLWorkerLauncher? Launcher { get; set; }

    protected internal override bool SpreadsOverProcesses => true;

    public override void _Process(double delta)
    {
        if (_status is not null) _watch?.Update(_status.Workers);
    }

    protected internal override IUpdateRoute? CreateRoute(RouteSetup setup)
    {
        if (setup.IsCheck) return null;
        if (setup.Worker is { } worker) return RouteAssembly.Worker(TransportSetting.CreateTransport(), JoinWithCopies(worker), SyncChooser);
        if (setup.LaunchMode != Academy.LaunchSettings.TrainMode || !SettingsAreValid(setup)) return null;
        if (ChoicesFor(setup) is not { } choices) return null;
        var context = new WorkerLaunchContext(setup.Scene, ProjectSettings.GlobalizePath("res://"), Engine.PhysicsTicksPerSecond);
        var launcher = (Launcher ?? new RLLocalWorkerLauncher()).CreateLauncher(context);
        bool needsRendering = SceneRoot is { } scene && RenderingSensors.In(scene);
        if (needsRendering && !launcher.CanRender)
        {
            setup.Diagnostics.Under(Name).Warn(MultiProcessCodes.NeedsRendering, nameof(Launcher),
                "A sensor in the scene needs rendering and this launcher starts headless workers only; the run trains in one process.");
            return null;
        }
        var route = CreateLearnerRoute(setup, choices, launcher, needsRendering);
        _learner = route.Learner;
        _status = route.Learner.Status;
        _gate = new PreviewPauseGate(() => GetTree(), _status);
        _watch = new WorkerWatch(id => EmitSignal(SignalName.WorkerJoined, id), (id, reason) => EmitSignal(SignalName.WorkerLost, id, reason));
        ProcessMode = ProcessModeEnum.Always;
        if (PreviewDuringUpdate == RLPreviewDuringUpdate.Pause && route.Scene == SceneDrive.Preview) KeepPollingWhilePaused();
        return route;
    }

    /// <summary>On the learner: its layout goes into the run's state, so a resumed run knows whether it still spreads the same way.</summary>
    protected internal override void ConfigureRun(RunSetup setup)
    {
        if (setup.Role == ProcessRole.Learner && _learner is { } learner) setup.State.Add(LayoutState, new LearnerLayoutState(learner), optional: true);
    }

    protected internal override TrainingCallback? CreateCallback() =>
        _gate is { } gate && PreviewDuringUpdate == RLPreviewDuringUpdate.Pause ? new PreviewPause(gate) : null;

    RLTransport TransportSetting => Transport ?? new RLTcpTransport();

    /// <summary>The rule both the learner and its workers choose each behavior's strategy by (the same scene, so the same node); null: the built-ins.</summary>
    Func<LearningMode, SyncStrategy>? SyncChooser => Sync is { } sync ? sync.For : null;

    /// <summary>The worker's arguments, and its scene's copy count set to what its layout says (before the copies are built).</summary>
    WorkerArgs JoinWithCopies(WorkerArgs worker)
    {
        if (SceneRoot is { } root) ArenaCopies.Set(root, worker.Copies);
        return worker;
    }

    bool SettingsAreValid(RouteSetup setup)
    {
        var diagnostics = setup.Diagnostics.Under(Name);
        if (WorkerCount < 1) diagnostics.Error(MultiProcessCodes.BadValue, nameof(WorkerCount), $"Worker count is {WorkerCount}; use 1 or more.");
        if (CopyCount < 1) diagnostics.Error(MultiProcessCodes.BadValue, nameof(CopyCount), $"Copy count is {CopyCount}; use 1 or more.");
        if (Restarts < 0) diagnostics.Error(MultiProcessCodes.BadValue, nameof(Restarts), $"Restarts is {Restarts}; use 0 or more.");
        if (setup.Workers is < 0)
            diagnostics.Error(MultiProcessCodes.BadValue, $"{RLContract.Launch.Meta}.{RLContract.LaunchKeys.Workers}",
                $"The launch asks for {setup.Workers} workers; use 0 (one process) or more.");
        return !diagnostics.HasErrors;
    }

    /// <summary>
    /// The layout this launch asks for: the Train menu's pick when it made one (no workers: one process, so no route; a
    /// number: that many workers, with the node's copies, so Auto copies are calibrated for them), else the node's own
    /// settings. Auto copies in a scene without an <c>RLArenaCopies</c> are one: there is nothing to calibrate.
    /// </summary>
    LayoutChoices? ChoicesFor(RouteSetup setup)
    {
        bool copiesFromScene = CopiesPerWorker != RLLayoutChoice.Fixed && !HasArenaCopies;
        int? fixedCopies = CopiesPerWorker == RLLayoutChoice.Fixed ? CopyCount : copiesFromScene ? 1 : null;
        return setup.Workers switch
        {
            0 => null,
            { } workers => new LayoutChoices(workers, fixedCopies, copiesFromScene),
            null => new LayoutChoices(Workers == RLLayoutChoice.Fixed ? WorkerCount : null, fixedCopies, copiesFromScene),
        };
    }

    LearnerRoute CreateLearnerRoute(RouteSetup setup, LayoutChoices choices, IWorkerLauncher launcher, bool needsRendering)
    {
        var diagnostics = setup.Diagnostics.Under(Name);
        bool hasCopies = HasArenaCopies;
        if (choices.CopiesPerWorker > 1 && !hasCopies)
            diagnostics.Warn(MultiProcessCodes.NoArenaCopies, nameof(CopyCount), $"Copies per worker is {choices.CopiesPerWorker}, but the scene has no RLArenaCopies.");
        var transport = TransportSetting;
        long seed = Engine.Singleton.HasMeta(RLContract.Meta.Seed) ? Engine.Singleton.GetMeta(RLContract.Meta.Seed).AsInt64() : 0;
        var learner = new Learner(transport.CreateTransport(), new LearnerOptions
        {
            Endpoint = transport.ListenEndpoint,
            Token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)),
            BuildId = BuildIdentity.Current,
            Layout = choices.Fixed,
            Launcher = launcher,
            NeedsRendering = needsRendering,
            Sync = SyncChooser,
            Restarts = Restarts,
            RunId = Guid.NewGuid().ToString("N"),
            Seed = seed,
            Scene = setup.Scene,
        });
        if (choices.AllFixed) return RouteAssembly.Learner(learner, null);
        var settings = new CalibrationSettings
        {
            Endpoint = transport.TrialEndpoint,
            MaxCopiesPerWorker = hasCopies ? CalibrationSettings.DefaultMaxCopiesPerWorker : 1,
            FixedWorkers = choices.Workers,
            FixedCopies = choices.SetCopies,
            NeedsRendering = needsRendering,
            Seed = seed,
        };
        var auto = CalibratedLayouts.Create(transport.CreateTransport(), launcher, settings, learner.Status, BuildIdentity.Current,
            WorkerOutput.Print, AllowLargerUpdates, Name);
        if (setup.Recalibrate) auto.Recalibrate();
        return RouteAssembly.Learner(learner, new ChosenLayouts(choices, auto));
    }

    /// <summary>The runner and its stepper keep polling the learner while the scene tree is paused, so an update can end and workers stay alive.</summary>
    void KeepPollingWhilePaused()
    {
        foreach (var sibling in GetParent().GetChildren())
            if (sibling is AcademyRunner runner) runner.ProcessMode = ProcessModeEnum.Always;
    }

    Node? SceneRoot => GetParent()?.GetParent();

    bool HasArenaCopies => SceneRoot is { } root && ArenaCopies.In(root).Count > 0;
}
