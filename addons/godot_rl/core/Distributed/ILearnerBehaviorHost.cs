using GodotRL.Distributed.Sync;
using GodotRL.Training;

namespace GodotRL.Distributed;

/// <summary>
/// The learner's side of one behavior: its session, the handle workers address it by, its sync strategy and round. The
/// learner makes one per session it was given (<see cref="Learner.Host"/>).
/// </summary>
public interface ILearnerBehaviorHost
{
    TrainingSession Session { get; }
    ushort Handle { get; }
    SyncStrategy Sync { get; }
    SyncRound Round { get; }
}
