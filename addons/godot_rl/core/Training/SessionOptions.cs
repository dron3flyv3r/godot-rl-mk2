using GodotRL.Curriculum;
using GodotRL.Distributed;
using GodotRL.Training.Session;

namespace GodotRL.Training;

/// <summary>
/// How a run goes: its length, what it keeps and where it writes.
/// <para>How a <see cref="TrainingSession"/> runs: budget, progress, keep-best, run folder, evaluation, curriculum.</para>
/// </summary>
public sealed record SessionOptions
{
    /// <summary>
    /// Steps to train for; null: until a stop condition or the user ends the run.
    /// <para>Set, it is also the trainer's <see cref="TrainerContext.TotalSteps"/> (schedules such as a decaying learning rate run over it).</para>
    /// </summary>
    public long? TotalSteps { get; init; }
    /// <summary>How many recent episodes make up the progress reward (100).</summary>
    public int ProgressEpisodes { get; init; } = 100;
    /// <summary>A reached goal is noted once and training goes on.</summary>
    public bool KeepTrainingAfterGoal { get; init; }
    /// <summary>Keep the model with the best progress reward as <c>best.rlmodel</c> (on).</summary>
    public bool KeepBest { get; init; } = true;
    /// <summary>How many checkpoint files to keep (5).</summary>
    public int KeepCheckpoints { get; init; } = 5;
    /// <summary>Evaluate every this many updates; null: progress comes from training episodes.</summary>
    public int? EvaluateEvery { get; init; }
    /// <summary>Episodes per evaluation (10).</summary>
    public int EvaluationEpisodes { get; init; } = 10;
    /// <summary>The run folder; null: nothing is written.</summary>
    public RunFolder? Folder { get; init; }
    /// <summary>Plays the evaluation episodes.</summary>
    public IEvaluationRunner? Evaluation { get; init; }
    /// <summary>
    /// The curriculum; null: none.
    /// <para>Null: no curriculum (stage <see cref="StageRef.None"/>, table version <see cref="TableVersion.None"/>).</para>
    /// </summary>
    public CurriculumDriver? Curriculum { get; init; }
    /// <summary>
    /// Whether the session saves the curriculum itself (on).
    /// <para>False when the driver is shared and saved once elsewhere (the Academy's run state).</para>
    /// </summary>
    public bool SaveCurriculum { get; init; } = true;
    /// <summary>
    /// What decides which model is the best; null: the default.
    /// <para>The one callback implementing <see cref="IProgressRanking"/>, else <c>DefaultRanking</c>.</para>
    /// </summary>
    public IProgressRanking? Ranking { get; init; }
    /// <summary>What rates the policy against its opponents; null: the run is judged by its reward.</summary>
    public IRatingSource? Rating { get; init; }
    /// <summary>
    /// Messages between processes; null: one process.
    /// <para>Module traffic across processes; null = a local router (<see cref="ProcessRole.Local"/>).</para>
    /// </summary>
    public ModuleRouter? Messages { get; init; }
    /// <summary>
    /// Where updates run; null: on the calling thread. One per session.
    /// <para>Where the trainer's updates run; null = <see cref="InlineUpdateRunner"/>. One runner per session.</para>
    /// </summary>
    public IUpdateRunner? UpdateRunner { get; init; }
}
