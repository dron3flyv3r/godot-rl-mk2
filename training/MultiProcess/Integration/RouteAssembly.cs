using System;
using GodotRL.Distributed;
using GodotRL.Distributed.Launch;
using GodotRL.Training;

namespace GodotRL.Training.MultiProcess.Integration;

/// <summary>
/// INTEGRATION POINT (stage 3): the two routes the runtime builds (<c>LearnerRoute</c> around a <c>Learner</c>,
/// <c>WorkerRoute</c> around a <c>WorkerClient</c>). <c>RLMultiProcess.CreateRoute</c> builds its routes only through here.
/// </summary>
internal static class RouteAssembly
{
    /// <summary>The learner route over a learner listening on <paramref name="options"/>' endpoint, with that learner's <c>Status</c>.</summary>
    public static LearnerSide Learner(ITransport transport, LearnerOptions options) =>
        throw new NotImplementedException("Stage 3: var learner = new Learner(transport, options); return new LearnerSide(new LearnerRoute(learner), learner.Status).");

    /// <summary>The route of a worker (or a calibration trial) that joins the learner named in <paramref name="args"/>.</summary>
    public static IUpdateRoute Worker(ITransport transport, WorkerArgs args) =>
        throw new NotImplementedException("Stage 3: return new WorkerRoute(new WorkerClient(transport, args)).");
}
