using System;
using GodotRL.Distributed.Evaluation;
using GodotRL.Training;

namespace GodotRL;

/// <summary>
/// How a module's behaviors are evaluated (<see cref="RunSetup.Evaluation"/>): after every <see cref="Every"/> updates,
/// <see cref="Episodes"/> episodes are played with that update's weights, frozen and deterministic, recording nothing. Their
/// mean reward is then the session's progress (what keep-best, goals and stop conditions read) in place of the training
/// episodes'. They are played where the scene runs: split over the workers in a multi-process run, or by this process
/// (<see cref="Distributed.Evaluation.EvaluationOnWorkers"/>), unless <see cref="Runner"/> plays them its own way.
/// </summary>
public sealed record EvaluationPlan
{
    public EvaluationPlan(int every, int episodes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(every, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(episodes, 1);
        Every = every;
        Episodes = episodes;
    }

    /// <summary>Updates between two evaluations (<see cref="SessionOptions.EvaluateEvery"/>).</summary>
    public int Every { get; }
    /// <summary>Episodes per evaluation, over every process that plays them (<see cref="SessionOptions.EvaluationEpisodes"/>).</summary>
    public int Episodes { get; }
    /// <summary>What bounds each process's share of an evaluation (<see cref="EvaluationCap"/>); none by default.</summary>
    public EvaluationCap Cap { get; init; }
    /// <summary>
    /// Makes the runner of one session once it is built and opened on its route; null: the episodes are played where
    /// the scene runs, through the route's module channels.
    /// </summary>
    public Func<EvaluationRunnerSetup, IEvaluationRunner>? Runner { get; init; }
}
