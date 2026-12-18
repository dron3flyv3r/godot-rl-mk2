using System;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// A worker's side of one behavior: sends its <c>Spec</c>, waits for the handle, loads each <c>Weights</c> into the
/// session's trainer and ships its steps as fragments by the plan the learner's strategy set.
/// </summary>
public sealed class WorkerBehaviorLink
{
    internal WorkerBehaviorLink(TrainingSession session)
    {
        Session = session;
        throw new NotImplementedException("WorkerBehaviorLink: step 5, part P2.");
    }

    public TrainingSession Session { get; }
    /// <summary>Null until the learner accepted the behavior's <c>Spec</c>.</summary>
    public ushort? Handle { get; }
    /// <summary>The newest policy version loaded; -1 before the first weights.</summary>
    public int Version { get; } = -1;
}
