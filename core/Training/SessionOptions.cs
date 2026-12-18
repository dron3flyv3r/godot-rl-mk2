using GodotRL.Curriculum;
using GodotRL.Distributed;
using GodotRL.Training.Session;

namespace GodotRL.Training;

/// <summary>How a <see cref="TrainingSession"/> runs: budget, progress, keep-best, run folder, evaluation, curriculum.</summary>
public sealed record SessionOptions
{
    /// <summary>
    /// Steps to train for; null = no budget (a stop condition or the user ends the run). Set, it is also the trainer's
    /// <see cref="TrainerContext.TotalSteps"/> (schedules such as a decaying learning rate run over it).
    /// </summary>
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
    /// <summary>Where the trainer's updates run; null = <see cref="InlineUpdateRunner"/>. One runner per session.</summary>
    public IUpdateRunner? UpdateRunner { get; init; }
}
