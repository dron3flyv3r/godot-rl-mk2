using System;
using GodotRL.Distributed.Evaluation;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// One session's evaluation as a module planned it (<see cref="RunSetup.Evaluation"/>): the options it sets, with a slot
/// for the runner, then (once the session is built and opened on its route) the runner that fills the slot. Without the
/// plan's own runner the episodes are played where the scene runs (<see cref="EvaluationOnWorkers"/>), addressed by the
/// handle the route gives the session.
/// </summary>
internal sealed class SessionEvaluation
{
    readonly EvaluationPlan _plan;
    readonly EvaluationSlot _slot = new();

    SessionEvaluation(EvaluationPlan plan) => _plan = plan;

    public static SessionEvaluation? Of(EvaluationPlan? plan) => plan is null ? null : new SessionEvaluation(plan);

    public SessionOptions Into(SessionOptions options) =>
        options with { EvaluateEvery = _plan.Every, EvaluationEpisodes = _plan.Episodes, Evaluation = _slot };

    /// <summary>After <c>route.Open(session)</c> and before the session begins.</summary>
    public void Fill(TrainingSession session, IUpdateRoute route)
    {
        var setup = new EvaluationRunnerSetup(session, route);
        if (_plan.Runner is { } runner)
        {
            _slot.Fill(runner(setup));
            return;
        }
        var handle = setup.Handle ?? throw new InvalidOperationException(
            $"{route.GetType().Name} gives no handle for '{session.Behavior}', so its evaluation cannot be asked for; a route that trains must answer HandleOf once a session is open.");
        _slot.Fill(new EvaluationOnWorkers(route.Messages, handle, result => session.OnEvaluated(result), _plan.Cap));
    }
}
