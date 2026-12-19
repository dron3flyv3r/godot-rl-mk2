using System;
using GodotRL.Distributed;
using GodotRL.Distributed.Calibration;
using GodotRL.Distributed.Launch;
using GodotRL.Distributed.Status;
using GodotRL.MultiProcess.Calibration;

namespace GodotRL.MultiProcess.Integration;

/// <summary>
/// The layout source Auto uses: this machine's cached layouts (<see cref="UserLayouts"/>) first, else a calibration that
/// starts trial workers with the run's own launcher and transport, fills the learner's status while it measures (the Live
/// page's "Calibrating" view) and sends what trial workers print to the same place as the learner's workers. Its
/// findings are reported under <paramref name="where"/>, the <c>RLMultiProcess</c> node's diagnostics path.
/// </summary>
internal static class CalibratedLayouts
{
    public static CalibratingLayoutSource Create(ITransport transport, IWorkerLauncher launcher, CalibrationSettings settings,
        LearnerStatus status, string buildId, Action<int, string> output, bool allowLargerUpdates, string where) =>
        new(UserLayouts.Open(), new LayoutCalibrator(transport, launcher, settings, status, buildId, output: output), allowLargerUpdates, where);
}
