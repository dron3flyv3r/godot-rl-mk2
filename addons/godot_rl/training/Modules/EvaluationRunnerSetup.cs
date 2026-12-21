using GodotRL.Distributed;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// What an <see cref="EvaluationPlan.Runner"/> gets: the session it evaluates for (hand results to
/// <see cref="TrainingSession.OnEvaluated"/>), already opened on the run's route, and that route.
/// </summary>
public sealed record EvaluationRunnerSetup(TrainingSession Session, IUpdateRoute Route)
{
    /// <summary>How the run's processes name the session's behavior (<see cref="IUpdateRoute.HandleOf"/>).</summary>
    public BehaviorHandle? Handle => Route.HandleOf(Session);
}
