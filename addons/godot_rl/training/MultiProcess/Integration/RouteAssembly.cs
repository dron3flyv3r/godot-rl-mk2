using System;
using Godot;
using GodotRL.Data;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Sync;
using GodotRL.MultiProcess.Calibration;
using GodotRL.MultiProcess.Launcher;
using GodotRL.Training;

namespace GodotRL.MultiProcess.Integration;

/// <summary>
/// The routes <c>RLMultiProcess</c> answers <c>CreateRoute</c> with: the learner's (a <see cref="LearnerRoute"/> around a
/// <see cref="Learner"/>), and, in a process the learner started, a worker's (<see cref="WorkerRoute"/>) or a calibration
/// trial's (<see cref="CalibrateRoute"/>), by the role its arguments name. Both sides carry <see cref="BuildIdentity.Current"/>.
/// </summary>
internal static class RouteAssembly
{
    /// <summary>
    /// The learner's route: its scene previews where its window can draw and idles where it cannot (headless, or rendering
    /// turned off); <paramref name="layouts"/> gives the layout when <paramref name="learner"/> has none yet (Auto). Every
    /// line its workers print goes to <see cref="WorkerOutput"/>.
    /// </summary>
    public static LearnerRoute Learner(Learner learner, ILayoutSource? layouts)
    {
        learner.WorkerOutput += WorkerOutput.Print;
        var scene = DisplayServer.WindowCanDraw() ? SceneDrive.Preview : SceneDrive.Idle;
        return new LearnerRoute(learner, scene, layouts);
    }

    /// <summary>
    /// The route of a process that joins the learner named in <paramref name="args"/>: a worker, which chooses each
    /// behavior's sync strategy by <paramref name="sync"/> as the learner did, or a calibration trial (which measures by
    /// the learner's <see cref="WorkerArgs.Trial"/> terms and runs its copy-isolation probe first when they ask for one).
    /// </summary>
    public static IUpdateRoute Worker(ITransport transport, WorkerArgs args, Func<LearningMode, SyncStrategy>? sync) => args.Role == ProcessRole.Calibrate
        ? new CalibrateRoute(new TrialWorker(transport, args, BuildIdentity.Current, CalibrationSettings.ForTrial(args)))
        : new WorkerRoute(new WorkerClient(transport, args) { BuildId = BuildIdentity.Current, Sync = sync });
}
