using System;
using Godot;
using GodotRL.Academy;
using GodotRL.Bridge;
using GodotRL.Config;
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
/// Spreads a training run over worker processes: a child of <c>RLAcademy</c> that answers <c>CreateRoute</c>. The process
/// that trains and previews is the learner (a window, or headless); headless workers run the game and send it steps. With
/// the node, a scene check still runs in one process, and a worker or calibration trial process (started by the learner) joins
/// the learner it names. The Train menu's Workers pick replaces the node's own layout for one launch (one process, a number
/// of workers, recalibrate). Without the node a run is one process, as always.
/// </summary>
[Tool]
[GlobalClass]
public partial class RLMultiProcess : RLAcademyModule
{
    /// <summary>A worker joined the run (it connected, or was started again).</summary>
    [Signal] public delegate void WorkerJoinedEventHandler(int id);
    /// <summary>A worker was lost: it is being started again, or gave up after its restarts.</summary>
    [Signal] public delegate void WorkerLostEventHandler(int id, string reason);

    RLLayoutChoice _workers;
    RLLayoutChoice _copiesPerWorker;
    LearnerStatus? _status;
    PreviewPauseGate? _gate;
    WorkerWatch? _watch;

    /// <summary>Auto: calibration picks how many workers. Fixed: <see cref="WorkerCount"/>.</summary>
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

    /// <summary>Worker processes of a run with Fixed workers.</summary>
    [Export(PropertyHint.Range, "1,256,1,or_greater")]
    [ShownWhen(nameof(Workers), RLLayoutChoice.Fixed)]
    public int WorkerCount { get; set; } = 4;

    /// <summary>Auto: calibration picks how many game copies a worker runs. Fixed: <see cref="CopyCount"/>. Ignored without an <c>RLArenaCopies</c>.</summary>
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

    /// <summary>Copies per worker of a run with Fixed copies; replaces the <c>RLArenaCopies</c> count in workers.</summary>
    [Export(PropertyHint.Range, "1,256,1,or_greater")]
    [ShownWhen(nameof(CopiesPerWorker), RLLayoutChoice.Fixed)]
    public int CopyCount { get; set; } = 1;

    /// <summary>
    /// How the learner takes steps; empty chooses by each behavior's algorithm (on-policy: synchronous rollouts, off-policy:
    /// streamed steps). A set strategy is used for the behaviors it serves; the others keep their algorithm's.
    /// </summary>
    [Export] public RLSyncStrategy? Sync { get; set; }

    /// <summary>Times a worker is started again after it is lost, before it is given up.</summary>
    [Export(PropertyHint.Range, "0,20,1,or_greater")]
    public int Restarts { get; set; } = 3;

    /// <summary>What the learner's window does while an update runs. Without a window it does nothing.</summary>
    [Export] public RLPreviewDuringUpdate PreviewDuringUpdate { get; set; } = RLPreviewDuringUpdate.KeepRunning;

    /// <summary>Lets Auto pick a layout whose agents raise the update size past Steps Per Update (see the algorithm's step floor).</summary>
    [Export] public bool AllowLargerUpdates { get; set; }

    /// <summary>How learner and workers talk; empty is TCP on this machine's loopback address, on a free port.</summary>
    [ExportGroup("Advanced")]
    [Export] public RLTransport? Transport { get; set; }

    /// <summary>How workers are started; empty starts headless Godot processes on this machine.</summary>
    [Export] public RLWorkerLauncher? Launcher { get; set; }

    public override void _ValidateProperty(Godot.Collections.Dictionary property) => ShownWhenRules.Apply(this, property);

    public override void _Process(double delta)
    {
        if (_status is not null) _watch?.Update(_status.Workers);
    }

    protected internal override IUpdateRoute? CreateRoute(RouteSetup setup)
    {
        if (setup.IsCheck) return null;
        if (setup.Worker is { } worker) return RouteAssembly.Worker(TransportSetting.CreateTransport(), JoinWithCopies(worker));
        if (setup.LaunchMode != Academy.LaunchSettings.TrainMode || !SettingsAreValid(setup)) return null;
        if (ChoicesFor(setup) is not { } choices) return null;
        var route = CreateLearnerRoute(setup, choices);
        _status = route.Learner.Status;
        _gate = new PreviewPauseGate(() => GetTree(), _status);
        _watch = new WorkerWatch(id => EmitSignal(SignalName.WorkerJoined, id), (id, reason) => EmitSignal(SignalName.WorkerLost, id, reason));
        ProcessMode = ProcessModeEnum.Always;
        if (PreviewDuringUpdate == RLPreviewDuringUpdate.Pause && route.Scene == SceneDrive.Preview) KeepPollingWhilePaused();
        return route;
    }

    protected internal override TrainingCallback? CreateCallback() =>
        _gate is { } gate && PreviewDuringUpdate == RLPreviewDuringUpdate.Pause ? new PreviewPause(gate) : null;

    RLTransport TransportSetting => Transport ?? new RLTcpTransport();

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
        if (setup.Workers is < 0) diagnostics.Error(MultiProcessCodes.BadValue, "", $"The launch asks for {setup.Workers} workers; use 0 (one process) or more.");
        return !diagnostics.HasErrors;
    }

    /// <summary>
    /// The layout this launch asks for: the Train menu's pick when it made one (no workers: one process, so no route; a
    /// number: that many workers, with the node's copies, so Auto copies are calibrated for them), else the node's own
    /// settings. Auto copies in a scene without an <c>RLArenaCopies</c> are one: there is nothing to calibrate.
    /// </summary>
    LayoutChoices? ChoicesFor(RouteSetup setup)
    {
        int? fixedCopies = CopiesPerWorker == RLLayoutChoice.Fixed ? CopyCount : HasArenaCopies ? null : 1;
        return setup.Workers switch
        {
            0 => null,
            { } workers => new LayoutChoices(workers, fixedCopies),
            null => new LayoutChoices(Workers == RLLayoutChoice.Fixed ? WorkerCount : null, fixedCopies),
        };
    }

    LearnerRoute CreateLearnerRoute(RouteSetup setup, LayoutChoices choices)
    {
        var diagnostics = setup.Diagnostics.Under(Name);
        bool hasCopies = HasArenaCopies;
        if (choices.CopiesPerWorker > 1 && !hasCopies)
            diagnostics.Warn(MultiProcessCodes.NoArenaCopies, nameof(CopyCount), $"Copies per worker is {choices.CopiesPerWorker}, but the scene has no RLArenaCopies.");
        var context = new WorkerLaunchContext(setup.Scene, ProjectSettings.GlobalizePath("res://"), Engine.PhysicsTicksPerSecond);
        var launcher = (Launcher ?? new RLLocalWorkerLauncher()).CreateLauncher(context);
        var transport = TransportSetting;
        long seed = Engine.Singleton.HasMeta(RLContract.Meta.Seed) ? Engine.Singleton.GetMeta(RLContract.Meta.Seed).AsInt64() : 0;
        var learner = new Learner(transport.CreateTransport(), new LearnerOptions
        {
            Endpoint = transport.ListenEndpoint,
            Token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)),
            BuildId = BuildIdentity.Current,
            Layout = choices.Fixed,
            Launcher = launcher,
            Sync = Sync is { } sync ? mode => sync.Serves(mode) ? sync.CreateStrategy() : SyncStrategy.For(mode) : null,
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
            FixedCopies = choices.CopiesPerWorker,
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
