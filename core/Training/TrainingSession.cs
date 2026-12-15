using System;
using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.Training.Session;

namespace GodotRL.Training;

public sealed record SessionOptions
{
    /// <summary>0 = no budget.</summary>
    public long TotalSteps { get; init; }
    public int ProgressEpisodes { get; init; } = 100;
    /// <summary>A reached goal is noted once; training goes on.</summary>
    public bool KeepTrainingAfterGoal { get; init; }
    public bool KeepBest { get; init; } = true;
    public int KeepCheckpoints { get; init; } = 5;
    /// <summary>Updates; 0 = progress from training episodes.</summary>
    public int EvaluateEvery { get; init; }
    public int EvaluationEpisodes { get; init; } = 10;
    /// <summary>Null: nothing written (tests, quick headless runs).</summary>
    public RunFolder? Folder { get; init; }
    public IEvaluationRunner? Evaluation { get; init; }
    /// <summary>Null: no curriculum (stage <see cref="StageRef.None"/>, table version <see cref="TableVersion.None"/>).</summary>
    public CurriculumDriver? Curriculum { get; init; }
}

/// <summary>
/// One behavior's run: a state machine with one after-update sequence (<see cref="EndUpdate"/>) and one finish
/// sequence (<see cref="Finish"/>). Every driver (TrainingLoop, the Academy) goes through it.
/// </summary>
public sealed class TrainingSession : IDisposable
{
    public TrainingSession(TrainerContext context, ITrainerFactory factory, SessionOptions options, CallbackList callbacks) =>
        throw new NotImplementedException();

    public SessionState State => throw new NotImplementedException();
    public bool IsActive => State is SessionState.Preflight or SessionState.Running;
    public FinishReason? Finished => throw new NotImplementedException();
    /// <summary>Null only when the factory failed (<see cref="SessionState.Failed"/>).</summary>
    public ITrainer? Trainer => throw new NotImplementedException();
    public TrainedPolicy Policy => throw new NotImplementedException();
    public TrainingContext Context => throw new NotImplementedException();

    public void BeginPreflight() => throw new NotImplementedException();
    public void Begin() => throw new NotImplementedException();
    /// <summary>BeforeUpdate callbacks; false if the run ended.</summary>
    public bool TryBeginUpdate() => throw new NotImplementedException();
    /// <summary>
    /// 1 progress candidate, 2 curriculum <c>AfterUpdate</c>, 3 speed + metric frame (non-finite → Diverged),
    /// 4 <c>OnMetrics</c>, 5 run folder, 6 <c>AfterUpdate</c>, 7 progress, 8 budget, 9 evaluation, 10 checkpoint.
    /// </summary>
    public void EndUpdate(in UpdateInfo info) => throw new NotImplementedException();
    /// <summary><see cref="TryBeginUpdate"/>, <c>Trainer.Update</c>, <see cref="EndUpdate"/>.</summary>
    public void UpdateNow() => throw new NotImplementedException();
    /// <summary><see cref="UpdateNow"/> when the trainer is ready.</summary>
    public void UpdateIfReady() => throw new NotImplementedException();
    public void OnEpisodeEnded(in EpisodeSummary episode) => throw new NotImplementedException();
    public void Record(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    public void OnEvaluated(in EvaluationResult result) => throw new NotImplementedException();
    public void Poll() => throw new NotImplementedException();
    /// <summary>The one transition to an end state. No-op once ended.</summary>
    public void Finish(FinishReason reason) => throw new NotImplementedException();
    public event Action<TrainingSession>? Ended;

    void RaiseEnded() => Ended?.Invoke(this);

    public void Dispose() => throw new NotImplementedException();
}

/// <summary>Steps an <see cref="IVectorEnv"/> with a session (trains) or a decider (plays).</summary>
public sealed class TrainingLoop
{
    public TrainingLoop(IVectorEnv env, TrainingSession session) => throw new NotImplementedException();
    public TrainingLoop(IVectorEnv env, IDecider decider, SeedSequence seeds) => throw new NotImplementedException();

    public long Steps => throw new NotImplementedException();
    public EpisodeWindow Episodes => throw new NotImplementedException();
    /// <summary>False once the session ended.</summary>
    public bool Step() => throw new NotImplementedException();

    public static TrainResult Run(IVectorEnv env, ITrainerFactory trainer, long totalSteps,
        IEnumerable<TrainingCallback>? callbacks = null, SessionOptions? options = null, long seed = 0) =>
        throw new NotImplementedException();

    public static EvaluationResult Evaluate(IVectorEnv env, IDecider decider, int episodes, SeedSequence seeds) =>
        throw new NotImplementedException();
}
