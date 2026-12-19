using Godot;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Layout;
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
    /// The learner's route: its scene previews with a window and idles headless; <paramref name="layouts"/> gives the layout
    /// when <paramref name="learner"/> has none yet (Auto). Every line its workers print goes to <see cref="WorkerOutput"/>.
    /// </summary>
    public static LearnerRoute Learner(Learner learner, ILayoutSource? layouts)
    {
        learner.WorkerOutput += WorkerOutput.Print;
        var scene = DisplayServer.GetName() == "headless" ? SceneDrive.Idle : SceneDrive.Preview;
        return new LearnerRoute(learner, scene, layouts);
    }

    /// <summary>
    /// The route of a process that joins the learner named in <paramref name="args"/>: a worker, or a calibration trial
    /// (which measures by the learner's <see cref="WorkerArgs.Trial"/> terms and runs its copy-isolation probe first when
    /// they ask for one).
    /// </summary>
    public static IUpdateRoute Worker(ITransport transport, WorkerArgs args) => args.Role == ProcessRole.Calibrate
        ? new CalibrateRoute(new TrialWorker(transport, args, BuildIdentity.Current, CalibrationSettings.ForTrial(args)))
        : new WorkerRoute(new WorkerClient(transport, args) { BuildId = BuildIdentity.Current });
}
