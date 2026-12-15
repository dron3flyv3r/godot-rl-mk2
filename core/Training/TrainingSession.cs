using System;
using System.Collections.Generic;
using GodotRL.Curriculum;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Seeding;
using GodotRL.Training.Session;

namespace GodotRL.Training;

public sealed record SessionOptions
{
    /// <summary>Steps to train for; null = no budget (a stop condition or the user ends the run).</summary>
    public long? TotalSteps { get; init; }
    public int ProgressEpisodes { get; init; } = 100;
    /// <summary>A reached goal is noted once; training goes on.</summary>
    public bool KeepTrainingAfterGoal { get; init; }
    public bool KeepBest { get; init; } = true;
    public int KeepCheckpoints { get; init; } = 5;
    /// <summary>Evaluate every this many updates; null = progress comes from training episodes.</summary>
    public int? EvaluateEvery { get; init; }
    public int EvaluationEpisodes { get; init; } = 10;
    /// <summary>Null: nothing written (tests, quick headless runs).</summary>
    public RunFolder? Folder { get; init; }
    public IEvaluationRunner? Evaluation { get; init; }
    /// <summary>Null: no curriculum (stage <see cref="StageRef.None"/>, table version <see cref="TableVersion.None"/>).</summary>
    public CurriculumDriver? Curriculum { get; init; }
    /// <summary>
    /// The session registers <see cref="Curriculum"/> in its state tree as <c>curriculum</c> (single-session runs:
    /// <see cref="TrainingLoop"/>). False when the driver is shared and saved once elsewhere (the Academy's run state).
    /// </summary>
    public bool SaveCurriculum { get; init; } = true;
    /// <summary>
    /// How progress readings rank for keep-best. Null: the one callback implementing
    /// <see cref="IProgressRanking"/>, else <c>new DefaultRanking(byStage: Curriculum?.StageCount &gt; 0)</c>.
    /// </summary>
    public IProgressRanking? Ranking { get; init; }
    /// <summary>Module traffic across processes; null = a local router (<see cref="ProcessRole.Local"/>).</summary>
    public ModuleRouter? Messages { get; init; }
}

/// <summary>
/// One behavior's run: a state machine with one after-update sequence (<see cref="EndUpdate"/>) and one finish
/// sequence (<see cref="Finish"/>). Every driver (TrainingLoop, the Academy) goes through it.
/// <para>Ranking: <see cref="SessionOptions.Ranking"/>, else the one callback implementing
/// <see cref="IProgressRanking"/> (two is <see cref="CallbackList.ExclusiveConflict"/>), else
/// <c>DefaultRanking(byStage: Curriculum?.StageCount &gt; 0)</c>.</para>
/// <para>Curriculum (when <see cref="SessionOptions.Curriculum"/> is set): ended episodes go to
/// <c>CurriculumDriver.OnEpisodeEnded</c>, game metrics to <c>OnMetric</c>, and step 2 of
/// <see cref="EndUpdate"/> calls <c>AfterUpdate(behavior, totalSteps)</c>. On a stage change the session
/// writes <c>stage_&lt;n&gt;_complete.rlmodel</c> when the source asks for it, clears the progress window,
/// starts a new <c>best_stage_&lt;n&gt;</c>, records <c>Std.Metrics.Lesson</c> and calls
/// <c>OnStageChanged</c> on every callback (the Academy's <c>LessonChanged</c> signal is one).</para>
/// </summary>
public sealed class TrainingSession : IDisposable
{
    public TrainingSession(TrainerContext context, ITrainerFactory factory, SessionOptions options, CallbackList callbacks) =>
        throw new NotImplementedException();

    public SessionState State => throw new NotImplementedException();
    public bool IsActive => State is SessionState.Preflight or SessionState.Running;
    public SessionOptions Options => throw new NotImplementedException();
    public FinishReason? Finished => throw new NotImplementedException();
    /// <summary>Null only when the factory failed (<see cref="SessionState.Failed"/>).</summary>
    public ITrainer? Trainer => throw new NotImplementedException();
    public TrainedPolicy Policy => throw new NotImplementedException();
    public TrainingContext Context => throw new NotImplementedException();
    public IProgressRanking Ranking => throw new NotImplementedException();

    public void BeginPreflight() => throw new NotImplementedException();
    public void Begin() => throw new NotImplementedException();
    /// <summary>BeforeUpdate callbacks; false if the run ended.</summary>
    public bool TryBeginUpdate() => throw new NotImplementedException();
    /// <summary>
    /// 1 progress candidate, 2 curriculum <c>AfterUpdate</c> (and its stage-change effects), 3 speed + metric
    /// frame (non-finite → Diverged), 4 <c>OnMetrics</c>, 5 run folder, 6 <c>AfterUpdate</c>, 7 progress,
    /// 8 budget, 9 evaluation, 10 checkpoint.
    /// </summary>
    public void EndUpdate(in UpdateInfo info) => throw new NotImplementedException();
    /// <summary><see cref="TryBeginUpdate"/>, <c>Trainer.Update</c>, <see cref="EndUpdate"/>.</summary>
    public void UpdateNow() => throw new NotImplementedException();
    /// <summary><see cref="UpdateNow"/> when the trainer is ready.</summary>
    public void UpdateIfReady() => throw new NotImplementedException();
    public void OnEpisodeEnded(in EpisodeSummary episode) => throw new NotImplementedException();
    /// <summary>A game metric from an agent whose draw had <paramref name="version"/>.</summary>
    public void Record(Metric metric, float value, TableVersion version) => throw new NotImplementedException();
    public void OnEvaluated(in EvaluationResult result) => throw new NotImplementedException();
    public void Poll() => throw new NotImplementedException();
    /// <summary>The one transition to an end state. No-op once ended.</summary>
    public void Finish(FinishReason reason) => throw new NotImplementedException();
    public event Action<TrainingSession>? Ended;

    void RaiseEnded() => Ended?.Invoke(this);

    public void Dispose() => throw new NotImplementedException();
}

/// <summary>
/// Steps an <see cref="IVectorEnv"/> with a session (trains) or a decider (plays). With
/// <c>SessionOptions.Curriculum</c> set, the loop makes an <see cref="EpisodeParams"/> over the driver, hands it to
/// <see cref="IVectorEnv.UseParams"/> before the first reset, tags each ended episode with its draw, and routes
/// game metrics and the after-update hook through the session as the Academy does; curriculum controllers are
/// testable in pure C# against a fake env.
/// </summary>
public sealed class TrainingLoop
{
    public TrainingLoop(IVectorEnv env, TrainingSession session) => throw new NotImplementedException();
    public TrainingLoop(IVectorEnv env, IDecider decider, SeedSequence seeds) => throw new NotImplementedException();

    public long Steps => throw new NotImplementedException();
    public EpisodeWindow Episodes => throw new NotImplementedException();
    /// <summary>False once the session ended.</summary>
    public bool Step() => throw new NotImplementedException();

    /// <summary><paramref name="totalSteps"/>: null = until a callback finishes the run.</summary>
    public static TrainResult Run(IVectorEnv env, ITrainerFactory trainer, long? totalSteps,
        IEnumerable<TrainingCallback>? callbacks = null, SessionOptions? options = null, long seed = 0) =>
        throw new NotImplementedException();

    public static EvaluationResult Evaluate(IVectorEnv env, IDecider decider, int episodes, SeedSequence seeds) =>
        throw new NotImplementedException();
}
