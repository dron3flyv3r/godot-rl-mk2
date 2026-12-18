namespace GodotRL.Distributed;

/// <summary>
/// How the processes of one run name a behavior to each other after its <c>Spec</c>: the number the learner gave it
/// (<see cref="ILearnerBehaviorHost.Handle"/>, sent to each worker in its <c>SpecAnswer</c>). One process numbers its own
/// sessions. The behavior's name crosses between processes only in the <c>Spec</c>; everything after it names the handle.
/// A route says a session's handle (<see cref="Training.IUpdateRoute.HandleOf"/>).
/// </summary>
public readonly record struct BehaviorHandle(ushort Value)
{
    public override string ToString() => $"behavior #{Value}";
}
