using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GodotRL.Config;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Distributed;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.Policies;
using GodotRL.State;
using GodotRL.Training.Session;

namespace GodotRL.Training;

/// <summary>
/// One behavior's training run, from start to finish. The Academy and <c>TrainingLoop</c> both drive one.
/// <para>A state machine with one after-update sequence (<see cref="EndUpdate"/>) and one finish sequence (<see cref="Finish"/>).
/// States: <c>Created</c> → <see cref="BeginPreflight"/> → <c>Preflight</c> (a throwaway run: its own trainer
/// from <c>Seeds.Spawn("preflight")</c>, no folder, callback errors collected) → <see cref="Begin"/> → <c>Running</c>
/// (a fresh run); <see cref="Finish"/> ends in <c>Finished</c> or <c>Failed</c> by the reason's status, once. A factory
/// that throws, or two callbacks answering one exclusive contract, leave the session <c>Failed</c> from the start.
/// Ranking: <see cref="SessionOptions.Ranking"/>, else the one callback implementing
/// <see cref="IProgressRanking"/> (two is <see cref="CallbackList.ExclusiveConflict"/>), else
/// <c>DefaultRanking(byStage: Curriculum?.StageCount &gt; 0)</c>.
/// Curriculum (when <see cref="SessionOptions.Curriculum"/> is set): <see cref="Begin"/> joins the behavior
/// (<c>CurriculumDriver.Join(behavior, totalSteps)</c>), ended episodes go to
/// <c>CurriculumDriver.OnEpisodeEnded</c>, game metrics to <c>OnMetric</c>, and step 2 of
/// <see cref="EndUpdate"/> calls <c>AfterUpdate(behavior, totalSteps)</c>. On a stage change the session
/// writes <c>stage_&lt;n&gt;_complete.rlmodel</c> when the source asks for it, clears the progress window,
/// starts a new <c>best_stage_&lt;n&gt;</c>, records <c>Std.Metrics.Lesson</c> and calls
/// <c>OnStageChanged</c> on every callback (the Academy's <c>LessonChanged</c> signal is one).</para>
/// </summary>
public sealed class TrainingSession : IDisposable
{
    static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    /// <summary>
    /// How every model a session writes or detaches is verified: against C# inference, with a gap in the GDScript
    /// runtime (an outside op) a warning, not an error.
    /// </summary>
    internal static readonly VerifyCases VerifyRows = new() { RequireGdScript = false };

    readonly TrainerContext _trainerContext;
    readonly ITrainerFactory _factory;
    readonly Action<StageRef> _onStageChanged;
    readonly Func<ModelFile?> _exportModel;
    readonly Dictionary<string, string> _metadata = new(StringComparer.Ordinal);
    readonly IUpdateRunner _runner;
    readonly List<EvaluationResult> _evaluatedDuringUpdate = new();
    bool _toldCapped;
    SessionRun? _run;
    StageRef _stage = StageRef.None;
    StageRef? _stageDuringUpdate;
    bool _updating;
    bool _listening;
    bool _finishing;

    /// <summary>Builds the trainer and the run; call <see cref="Begin"/> to start (<c>TrainingLoop</c> does).</summary>
    public TrainingSession(TrainerContext context, ITrainerFactory factory, SessionOptions options, CallbackList callbacks)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(callbacks);
        _trainerContext = context with { TotalSteps = options.TotalSteps ?? context.TotalSteps };
        _factory = factory;
        Options = options;
        Callbacks = callbacks;
        _runner = options.UpdateRunner ?? DefaultRunner(context.Role);
        Context = new TrainingContext(this);
        _onStageChanged = OnStageChanged;
        _exportModel = ExportModel;

        if (options.TotalSteps is { } budget && context.TotalSteps is { } trainerBudget && budget != trainerBudget)
            RLLog.Report(new Diagnostic(Severity.Warning, BudgetConflict, context.Behavior,
                $"The session's budget ({budget:N0} steps) and the trainer context's ({trainerBudget:N0}) differ; the session's is used."));

        if (options.Folder is not null) AddRunSections(callbacks, context.Behavior, factory, options.Curriculum is { StageCount: > 0 });
        if (callbacks.First<RunUpdateSize>() is null) callbacks.Add(new RunUpdateSize());
        Sections = options.Folder?.Sections ?? new RunSections();
        DescribeSections();
        var problems = new DiagnosticList();
        callbacks.Check(problems);
        Ranking = options.Ranking ?? callbacks.First<IProgressRanking>() ?? new DefaultRanking(byStage: options.Curriculum?.StageCount > 0);
        if (problems.HasErrors)
        {
            FailAtStart(new FinishReason(FinishKind.Failed, problems.ToString()) { Problems = problems.All.ToArray() });
            return;
        }
        _run = TryBuildRun(context.Seeds, preflight: false);
    }

    /// <summary>Created, preflight, running, finished or failed.</summary>
    public SessionState State { get; private set; }
    /// <summary>True while the run is in preflight or running.</summary>
    public bool IsActive => State is SessionState.Preflight or SessionState.Running;
    /// <summary>The options the session was made with.</summary>
    public SessionOptions Options { get; }
    /// <summary>Why the run ended; null while it goes on.</summary>
    public FinishReason? Finished { get; private set; }
    /// <summary>The algorithm at work; null when it could not be built.</summary>
    public ITrainer? Trainer => _run?.Trainer;
    /// <summary>The policy being trained.</summary>
    public TrainedPolicy Policy => _run?.Policy ?? throw new InvalidOperationException("The session has no trainer: " + Finished?.Describe());
    /// <summary>What the session's callbacks receive.</summary>
    public TrainingContext Context { get; }
    /// <summary>What decides which model is the best.</summary>
    public IProgressRanking Ranking { get; }
    /// <summary>
    /// What the run reports in <c>run.json</c> and to the editor.
    /// <para>Its shape and every callback that is a section.</para>
    /// </summary>
    public RunSections Sections { get; }

    internal CallbackList Callbacks { get; }
    /// <summary>The name of the behavior.</summary>
    public string Behavior => _trainerContext.Behavior;
    internal TrainerContext TrainerContext => _trainerContext;
    internal bool IsPreflight => _run?.IsPreflight ?? false;
    internal TimeSpan Elapsed => _run?.Elapsed ?? TimeSpan.Zero;

    /// <summary>Starts the wall clock and the speed window again from now (a learner that waited for its layout).</summary>
    internal void RestartClocks() => _run?.RestartClocks();
    internal TrainingClock Clock => new(Trainer?.TotalSteps ?? 0, Options.TotalSteps, Trainer?.UpdateCount ?? 0) { SlowestSteps = Link?.SlowestSteps };
    /// <summary>The sessions this one ends with; null when its agents share no environment with another behavior's.</summary>
    internal SessionLink? Link { get; set; }
    /// <summary>An update ended with the budget's steps taken; the run goes on while a linked session has not come this far.</summary>
    internal bool HasReachedBudget { get; private set; }
    internal EpisodeWindow ProgressWindow => Run.Progress;
    internal ProgressReading? LastProgress => _run?.LastProgress;
    internal ProgressReading? BestProgress => _run?.Best.Best;
    /// <summary>The run's saved parts: <c>trainer</c>, <c>session</c>, <c>curriculum</c> (when saved here), <c>callbacks/…</c>.</summary>
    internal StateTree StateTree => Run.State;
    /// <summary>The last update's frame (empty before the first update).</summary>
    internal MetricFrame LastFrame => Run.Frame;
    /// <summary>The game metrics recorded since the last update (a worker ships and clears them with each fragment).</summary>
    internal GameMetrics GameMetrics => Run.Game;

    SessionRun Run => _run ?? throw new InvalidOperationException("The session has no trainer: " + Finished?.Describe());
    CurriculumDriver? Curriculum => Options.Curriculum;

    /// <summary>Starts a short throwaway run that finds problems before the real one.</summary>
    public void BeginPreflight()
    {
        if (State != SessionState.Created) throw new InvalidOperationException($"Preflight starts from Created, not {State}.");
        _run!.Dispose();
        _run = TryBuildRun(_trainerContext.Seeds.Spawn("preflight"), preflight: true);
        if (_run is null) return;
        State = SessionState.Preflight;
        _run.StartClocks();
        Callbacks.TrainingStarted(Context);
    }

    /// <summary>Starts the run, or resumes it when the run folder holds a checkpoint.</summary>
    public void Begin()
    {
        if (State == SessionState.Preflight)
        {
            _run!.Dispose();
            _run = TryBuildRun(_trainerContext.Seeds, preflight: false);
            if (_run is null) return;
        }
        else if (State != SessionState.Created) throw new InvalidOperationException($"A run begins from Created or Preflight, not {State}.");

        State = SessionState.Running;
        HasReachedBudget = false;
        if (Options.Folder is { IsResumed: true } && !Resume()) return;
        _stage = Curriculum?.Stage ?? StageRef.None;
        if (Curriculum is not null)
        {
            Curriculum.Join(Behavior, Run.Trainer.TotalSteps);
            Curriculum.StageChanged += _onStageChanged;
            _listening = true;
        }
        Options.Folder?.WriteRunJson(RunStatus.Running);
        _run!.StartClocks();
        Callbacks.TrainingStarted(Context);
    }

    /// <summary>Opens an update: callbacks run first. False when the run ended or updates run in another process.</summary>
    public bool TryBeginUpdate()
    {
        EndWithPartners();
        if (!IsActive || !_runner.UpdatesLocally) return false;
        Callbacks.BeforeUpdate(Context);
        if (!IsActive) return false;
        _trainerContext.Pace.SlowestSteps = Link?.SlowestSteps;
        Run.Speed.Pause();
        _updating = true;
        return true;
    }

    /// <summary>
    /// Closes an update: metrics, files, callbacks, stop checks.
    /// <para>1 progress candidate, 2 curriculum <c>AfterUpdate</c> (and its stage-change effects), 3 speed + metric
    /// frame (non-finite → Diverged), 4 <c>OnMetrics</c>, 5 run folder, 6 <c>AfterUpdate</c>, 7 progress,
    /// 8 budget, 9 evaluation, 10 checkpoint. Returns after any step that ended the run.</para>
    /// </summary>
    public void EndUpdate(in UpdateInfo info)
    {
        _updating = false;
        if (!IsActive) return;
        var run = Run;
        if (_stageDuringUpdate is { } changedMeanwhile)
        {
            _stageDuringUpdate = null;
            ApplyStageChange(changedMeanwhile);
        }

        ProgressReading? candidate = Options.EvaluateEvery is null && run.Progress.Full
            ? new ProgressReading(run.Progress.MeanReward, _stage, FromEvaluation: false) { Rating = Options.Rating?.Rating }
            : null;

        if (Curriculum is not null && !run.IsPreflight) Curriculum.AfterUpdate(Behavior, info.TotalSteps);
        if (!IsActive) return;

        var frame = FillFrame(run, info);
        if (FirstNonFinite(frame) is { } diverged)
        {
            Finish(new FinishReason(FinishKind.Diverged, $"{diverged.Metric.Name} is {diverged.Value}"));
            return;
        }

        run.Metrics?.OnMetrics(frame, Context);
        Callbacks.Metrics(frame, Context);
        if (!IsActive) return;

        if (Options.Folder is { } folder && !run.IsPreflight)
        {
            WriteModel(folder, RunFolder.Model);
            folder.WriteRunJson(RunStatus.Running);
        }

        Callbacks.AfterUpdate(info, Context);
        if (!IsActive) return;

        if (candidate is { } reading) Progress(reading);
        if (!IsActive) return;
        if (!TakeHeldEvaluations()) return;

        HasReachedBudget = info.TotalSteps >= Options.TotalSteps;
        if (HasReachedBudget && Link is null or { AllReachedBudget: true })
            RequestFinish(new FinishReason(FinishKind.Completed, $"reached {Options.TotalSteps:N0} steps"));
        if (!IsActive) return;

        if (Options is { EvaluateEvery: { } every, Evaluation: { } evaluation } && every > 0 && info.Update % every == 0 && !run.IsPreflight)
            evaluation.Start(run.Trainer.Snapshot(), Options.EvaluationEpisodes);

        if (run.CheckpointRequested) WriteCheckpoint(info.Update);
        run.Speed.Resume();
    }

    /// <summary>
    /// Makes one update now.
    /// <para><see cref="TryBeginUpdate"/>, then <c>Trainer.Update</c> on the session's <see cref="IUpdateRunner"/>, then
    /// <see cref="EndUpdate"/> when it ended: at once inline, at a later <see cref="Poll"/> in the background.</para>
    /// </summary>
    public void UpdateNow()
    {
        if (!TryBeginUpdate()) return;
        _runner.Start(Run.Trainer);
        CompleteUpdate();
    }

    /// <summary>
    /// Makes an update when the trainer has enough steps.
    /// <para>When no update is running and the session updates in this process (never on a worker, whose learner updates).</para>
    /// </summary>
    public void UpdateIfReady()
    {
        if (IsActive && _runner.UpdatesLocally && !_updating && Run.Trainer.ReadyToUpdate) UpdateNow();
    }

    /// <summary>
    /// True while an update runs in the background.
    /// <para>An update is running on the session's runner (a background update between its start and its end).</para>
    /// </summary>
    public bool IsUpdating => _updating;

    /// <summary>
    /// While set, an ended update stays open until <see cref="ReleaseUpdate"/>: a learner whose behaviors update side by side
    /// completes them in one order, whichever ends first.
    /// </summary>
    internal bool HoldsUpdateEnd { get; set; }
    /// <summary>The update that runs has ended and waits to be completed.</summary>
    internal bool HasEndedUpdate => _runner.HasEnded;

    internal void ReleaseUpdate()
    {
        HoldsUpdateEnd = false;
        if (_runner.IsRunning) CompleteUpdate();
    }

    /// <summary>The started update's end, once it has ended: <see cref="EndUpdate"/>, or <c>Failed</c> when it threw.</summary>
    void CompleteUpdate()
    {
        if (HoldsUpdateEnd) return;
        if (!_runner.TryComplete(out var info, out var error)) return;
        if (error is not null)
        {
            _updating = false;
            Finish(UpdateFailed(error));
            return;
        }
        EndUpdate(info);
    }

    /// <summary>
    /// Tells the session an episode ended.
    /// <para>Each reward source's total is recorded as its <c>reward/&lt;name&gt;</c> metric: the mean over the update's
    /// episodes, 0 for one in which it paid nothing. A curriculum hears each episode's total. The chart starts at the source's first payment.</para>
    /// </summary>
    public void OnEpisodeEnded(in EpisodeSummary episode)
    {
        if (!IsActive) return;
        var run = Run;
        run.AddEpisode(episode, CountsForProgress(episode));
        if (Curriculum is not null && !run.IsPreflight) TellCurriculum(Curriculum, episode, run.Rewards.Sources);
        run.Metrics?.OnEpisodeEnded(episode, Context);
        Callbacks.EpisodeEnded(episode, Context);
    }

    void TellCurriculum(CurriculumDriver curriculum, in EpisodeSummary episode, IReadOnlyList<RewardSource> sources)
    {
        curriculum.OnEpisodeEnded(Behavior, episode);
        for (int i = 0; i < sources.Count; i++) curriculum.OnMetric(sources[i].Metric, episode.TotalOf(sources[i]), episode.TableVersion);
    }

    /// <summary>Records a game metric from an agent whose parameters had <paramref name="version"/>.</summary>
    public void Record(Metric metric, float value, TableVersion version)
    {
        if (!IsActive) return;
        Run.Game.Record(metric, value, version);
        if (Curriculum is not null && !Run.IsPreflight) Curriculum.OnMetric(metric, value, version);
    }

    /// <summary>
    /// Takes an evaluation's result as the progress reward.
    /// <para>It goes into the metrics file (<c>eval/reward</c>, <c>eval/length</c>); an empty one is a refusal, logged once. One that comes while
    /// an update runs is held until that update's after-update steps, so the kept best model is never exported from a trainer that is being updated.</para>
    /// </summary>
    public void OnEvaluated(in EvaluationResult result)
    {
        if (!IsActive) return;
        if (_updating)
        {
            _evaluatedDuringUpdate.Add(result);
            return;
        }
        if (result.Episodes == 0)
        {
            RLLog.WarnOnce(EvaluationRefused, "The evaluation runner played no episodes; progress comes from the next evaluation.", Behavior);
            return;
        }
        if (result.Truncated > 0 && !_toldCapped)
        {
            _toldCapped = true;
            RLLog.Info($"An evaluation of '{Behavior}' ended {result.Truncated} of its {result.Episodes} episodes at the cap on the RLEvaluation node; their reward counts as far as they got. Later evaluations are not reported again.");
        }
        Run.Metrics?.OnEvaluated(result, Context);
        Progress(new ProgressReading(result.MeanReward, _stage, FromEvaluation: true));
    }

    /// <summary>The results held during the update, in the order they came; false if one ended the run.</summary>
    bool TakeHeldEvaluations()
    {
        for (int i = 0; i < _evaluatedDuringUpdate.Count && IsActive; i++) OnEvaluated(_evaluatedDuringUpdate[i]);
        _evaluatedDuringUpdate.Clear();
        return IsActive;
    }

    /// <summary>An evaluation played no episodes.</summary>
    public static readonly DiagnosticCode EvaluationRefused = new("training.evaluation_refused", Severity.Warning,
        "An evaluation played no episodes, so it gave no progress.",
        "Check that the evaluation's agents reach the end of their episodes (Max Decisions, or end_episode() in your code).");
    /// <summary>The session and its trainer got different step budgets.</summary>
    public static readonly DiagnosticCode BudgetConflict = new("session.budget_conflict", Severity.Warning,
        "The training session and its trainer were given different step budgets; the session's is used.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");
    /// <summary>The written model would not act like the trained policy.</summary>
    public static readonly DiagnosticCode ExportVerifyFailed = new("session.export_verify_failed", Severity.Error,
        "The model file exported at the end of training acts unlike the trained policy, so it was not written.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    /// <summary>Call often: runs <c>OnPoll</c> about once a second and finishes background updates.</summary>
    public void Poll()
    {
        EndWithPartners();
        if (!IsActive) return;
        if (_runner.IsRunning) CompleteUpdate();
        if (!IsActive) return;
        Context.Messages.Poll();
        Options.Evaluation?.Poll();
        if (!IsActive) return;
        var run = Run;
        if (_updating || run.LastPoll is { } last && run.Elapsed - last < PollInterval) return;
        run.LastPoll = run.Elapsed;
        Callbacks.Poll(Context);
    }

    /// <summary>Ends the run: saves the model and tells the callbacks. Does nothing once ended.</summary>
    public void Finish(FinishReason reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        if (State is SessionState.Finished or SessionState.Failed || _finishing) return;
        _finishing = true;
        if (WaitForUpdate() is { } updateError) reason = UpdateFailed(updateError);
        bool wasRunning = State == SessionState.Running;
        Options.Evaluation?.Cancel();
        StopListening();
        if (wasRunning && reason.KeepsTraining && Options.Folder is { } folder && _run is { } run)
        {
            WriteModel(folder, RunFolder.Model);
            WriteCheckpoint(run.Trainer.UpdateCount);
        }
        State = reason.Status == RunStatus.Failed ? SessionState.Failed : SessionState.Finished;
        Finished = reason;
        if (!IsPreflight) Options.Folder?.WriteRunJson(reason.Status, reason);
        if (!IsPreflight) Link?.OnEnded(this);
        _run?.Metrics?.Dispose();
        if (_run is not null) Callbacks.Finished(reason, Context);
        RaiseEnded();
    }

    /// <summary>
    /// Ends the run because its trainer refused the game's steps: an image on another scale, a mask that allows no choice.
    /// <para>The problems go to the run's diagnostics, under their own codes. What was learned until then is sound, so the model
    /// and a checkpoint are saved. On a worker the learner is told, and ends the behavior for the whole run.</para>
    /// </summary>
    public void FailOnSteps(DiagnosticException problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (!IsActive) return;
        RefusedSteps = problem.Diagnostics.All.ToArray();
        Callbacks.Collected.AddRange(problem.Diagnostics);
        Finish(new FinishReason(FinishKind.Failed, problem.Message, ByType: _run?.Trainer.GetType().Name)
        {
            Problems = RefusedSteps, TrainerIntact = true,
        });
    }

    /// <summary>What was wrong with the steps that ended the run (<see cref="FailOnSteps"/>); null for any other end. A worker tells its learner.</summary>
    internal IReadOnlyList<Diagnostic>? RefusedSteps { get; private set; }

    /// <summary>
    /// Links this run and <paramref name="other"/>, and every run either is linked to: their behaviors need each other to learn.
    /// <para>They complete together, once every one has reached its budget, and any other end of one ends all. Schedules
    /// follow the slowest.</para>
    /// </summary>
    public void EndTogetherWith(TrainingSession other) => SessionLink.Join(this, other);

    /// <summary>Ends the run when a session it is linked to has ended. Called where a session may end: between updates.</summary>
    internal void EndWithPartners()
    {
        if (IsActive && !IsPreflight && Link?.EndFor(this) is { } reason) Finish(reason);
    }

    /// <summary>Raised once the run has ended.</summary>
    public event Action<TrainingSession>? Ended;

    /// <summary>
    /// Writes <c>run.json</c> again after the end, for a section that changed since.
    /// <para>Writes run.json again with the end the session recorded, for a section that changed after it ended (a learner's
    /// workers, which stop after its last session ended). Nothing for a preflight or a session that has not ended.</para>
    /// </summary>
    public void RewriteRunJson()
    {
        if (Finished is { } finished && !IsPreflight) Options.Folder?.WriteRunJson(finished.Status, finished);
    }

    void RaiseEnded() => Ended?.Invoke(this);

    /// <summary>Frees the trainer and stops any running update.</summary>
    public void Dispose()
    {
        StopListening();
        WaitForUpdate();
        _runner.Dispose();
        _run?.Dispose();
    }

    /// <summary>
    /// A running update ends before the trainer is read or freed; its after-update steps are skipped. Returns what it
    /// threw, if it did: the trainer stopped partway, so the session fails instead of saving it.
    /// </summary>
    Exception? WaitForUpdate()
    {
        if (!_runner.IsRunning) return null;
        _runner.Wait();
        _runner.TryComplete(out _, out var error);
        _updating = false;
        return error;
    }

    FinishReason UpdateFailed(Exception error) =>
        new(FinishKind.Failed, $"the update threw {error.GetType().Name}: {error.Message}", ByType: _run?.Trainer.GetType().Name);

    // ---- Requests from callbacks ---------------------------------------------------------------------------------

    /// <summary>
    /// <c>ctx.Finish</c>: a note in preflight; with <see cref="SessionOptions.KeepTrainingAfterGoal"/> a reached goal
    /// (<c>Completed</c>, <c>StopCondition</c>) is logged once per kind and callback and training goes on.
    /// </summary>
    internal void RequestFinish(FinishReason reason)
    {
        if (!IsActive) return;
        if (IsPreflight)
        {
            Callbacks.Collected.Info(FinishNote, reason.By ?? Behavior, "would have finished: " + reason.Describe());
            return;
        }
        if (Options.KeepTrainingAfterGoal && reason.Kind is FinishKind.Completed or FinishKind.StopCondition)
        {
            if (Run.NotedGoals.Add((reason.Kind, reason.By)))
                RLLog.Info($"\"{Behavior}\" reached a goal and keeps training: {reason.Describe()}");
            return;
        }
        Finish(reason);
    }

    /// <summary>A scene check found that the run would finish.</summary>
    public static readonly DiagnosticCode FinishNote = new("training.would_finish", Severity.Info,
        "The scene check found that this training would finish (for example a goal is already met).",
        "Nothing to fix: it tells you what a real run would do.");

    internal void RequestCheckpoint()
    {
        if (IsActive) Run.CheckpointRequested = true;
    }

    // ---- The steps ---------------------------------------------------------------------------------------------

    SessionRun? TryBuildRun(Seeding.SeedSequence seeds, bool preflight)
    {
        try
        {
            var trainer = _factory.Create(_trainerContext with { Seeds = seeds });
            return new SessionRun(trainer, Options, Callbacks, Ranking, preflight);
        }
        catch (Exception e)
        {
            var problems = e is DiagnosticException known ? known.Diagnostics.All.ToArray() : [];
            FailAtStart(new FinishReason(FinishKind.Failed, $"the trainer could not be built: {e.Message}", ByType: _factory.GetType().Name)
            {
                Problems = problems,
            });
            return null;
        }
    }

    /// <summary>
    /// The runner of a session built without one: inline, or none at all for a role that joins a learner (its learner
    /// updates), so a worker's session never updates locally even when its route's runner was not passed.
    /// </summary>
    static IUpdateRunner DefaultRunner(ProcessRole role) => role.JoinsLearner() ? new RemoteUpdateRunner() : new InlineUpdateRunner();

    /// <summary>
    /// A session that writes a run folder describes its run and its progress in run.json, whoever drives it; a caller's own
    /// <see cref="RunDescription"/> or <see cref="RunProgress"/> (with a run name, scene or seed) is kept.
    /// </summary>
    static void AddRunSections(CallbackList callbacks, string behavior, ITrainerFactory factory, bool hasLessons)
    {
        if (hasLessons && callbacks.First<RunCurriculum>() is null) callbacks.Add(new RunCurriculum());
        if (callbacks.First<RunDescription>() is null) callbacks.Add(new RunDescription(behavior) { Algorithm = factory as AlgorithmConfig });
        if (callbacks.First<RunProgress>() is null) callbacks.Add(new RunProgress());
    }

    /// <summary>The session's shape, then every callback that is an <see cref="IRunSection"/>; a taken key is reported.</summary>
    void DescribeSections()
    {
        var problems = new DiagnosticList();
        Sections.Describe(new RunShape(_trainerContext), problems);
        Sections.Describe(new RunNetwork(this), problems);
        foreach (var callback in Callbacks)
            if (callback is IRunSection section) Sections.Describe(section, problems);
        foreach (var problem in problems.All) RLLog.Report(problem);
    }

    void FailAtStart(FinishReason reason)
    {
        _run = null;
        State = SessionState.Failed;
        Finished = reason;
        Link?.OnEnded(this);
        Options.Folder?.WriteRunJson(reason.Status, reason);
        RaiseEnded();
    }

    /// <summary>
    /// The newest checkpoint, read through the network's renames. Every problem is reported under its own code, scoped to
    /// the behavior (a stale rename is a warning, never fatal); one that stops the resume fails the session.
    /// </summary>
    bool Resume()
    {
        var problems = new DiagnosticList();
        var renaming = Run.Trainer.Get<GraphPolicy>() is { } policy ? new Models.Renaming.CheckpointRenaming(policy) : null;
        bool resumed = Run.Checkpoints!.TryResume(Run.Trainer.Signature, problems, renaming);
        foreach (var problem in problems.All) RLLog.Report(problem with { Path = Behavior + ": " + problem.Path });
        if (resumed) return true;
        Finish(new FinishReason(FinishKind.Failed, "cannot resume: " + problems) { Problems = problems.All.ToArray() });
        return false;
    }

    bool CountsForProgress(in EpisodeSummary episode) =>
        Curriculum is null || (!episode.TableVersion.IsPinned && Curriculum.IsCurrent(episode.Stage));

    MetricFrame FillFrame(SessionRun run, in UpdateInfo info)
    {
        var frame = run.Frame;
        frame.Clear();
        frame.Step = info.TotalSteps;
        var update = info.Metrics;
        for (int i = 0; i < update.Count; i++)
        {
            var (metric, value) = update[i];
            frame.Record(metric, value);
        }
        frame.Record(Std.Metrics.StepsPerSecond, run.Speed.Sample(info.TotalSteps));
        if (run.EpisodesSinceUpdate > 0)
        {
            frame.Record(Std.Metrics.EpisodeReward, (float)(run.EpisodeRewardSum / run.EpisodesSinceUpdate));
            frame.Record(Std.Metrics.EpisodeLength, (float)run.EpisodeLengthSum / run.EpisodesSinceUpdate);
            run.Rewards.MeanInto(frame, run.EpisodesSinceUpdate);
        }
        if (run.Recent.Count > 0)
        {
            frame.Record(Std.Metrics.SuccessRate, run.Recent.Rate(EpisodeResult.Success));
            frame.Record(Std.Metrics.FailureRate, run.Recent.Rate(EpisodeResult.Failure));
        }
        if (Curriculum is not null && !_stage.IsNone) frame.Record(Std.Metrics.Lesson, _stage.Index);
        run.Game.ReduceInto(frame);
        run.Game.Clear();
        run.ClearEpisodesSinceUpdate();
        return frame;
    }

    static (Metric Metric, float Value)? FirstNonFinite(MetricFrame frame)
    {
        for (int i = 0; i < frame.Count; i++)
            if (!float.IsFinite(frame[i].Value)) return frame[i];
        return null;
    }

    void Progress(in ProgressReading reading)
    {
        var run = Run;
        run.LastProgress = reading;
        if (Options.KeepBest) run.Best.Offer(reading, _exportModel);
        Callbacks.Progress(reading, Context);
    }

    /// <summary>
    /// The final-level model with the metadata every callback's <c>OnExport</c> adds; every model file the session
    /// writes comes from here. A trainer with a <see cref="PolicyModel"/> has the file checked by
    /// <see cref="ModelExport.Verify"/>: a file that acts unlike the policy is reported (<see cref="ExportVerifyFailed"/>)
    /// and null, so no file is overwritten by it. An op the GDScript runtime lacks is not a failure here (a researcher's
    /// own op): the export already warns about it.
    /// </summary>
    ModelFile? ExportModel()
    {
        _metadata.Clear();
        Callbacks.Export(_metadata, Context);
        var trainer = Run.Trainer;
        var policy = trainer.Get<PolicyModel>();
        if (policy is not null) _metadata[ModelOrigin.VerifiedBy] = ModelOrigin.CSharpRuntime;
        var model = trainer.Export(ModelLevel.Final, _metadata);
        if (policy is null) return model;
        var report = ModelExport.Verify(model, policy, VerifyRows);
        if (report.Passed) return model;
        RLLog.Report(new Diagnostic(Severity.Error, ExportVerifyFailed, Behavior,
            $"the exported model acts unlike the trained policy, so it was not written: {report.Diagnostics}"));
        return null;
    }

    /// <summary>The policy as it is now, as a model file; null when its export does not act like it.</summary>
    public ModelFile? CurrentModel() => ExportModel();

    void WriteModel(RunFolder folder, string name)
    {
        if (ExportModel() is { } model) folder.WriteModel(name, model);
    }

    void WriteCheckpoint(int update)
    {
        Run.CheckpointRequested = false;
        if (Run.Checkpoints is not { } checkpoints) return;
        string path;
        try
        {
            path = checkpoints.Write(update, Run.Trainer.Signature);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ReportLostCheckpoint(e.Message);
            return;
        }
        Callbacks.Checkpoint(update, path, Context);
    }

    internal void WriteStateTo(string path, StateContents contents) =>
        CheckpointFile.Write(path, Run.State, Run.Trainer.Signature, contents);

    /// <summary>A checkpoint could not be written.</summary>
    public static readonly DiagnosticCode CheckpointNotWritten = new("checkpoint.not_written", Severity.Warning,
        "A checkpoint could not be written, so the run cannot be resumed from this point. Training goes on.",
        "Free some disk space, or pick another Runs Folder on the Academy that GodotRL may write to. The next checkpoint is tried as usual.");

    void ReportLostCheckpoint(string why)
    {
        if (Run.ReportedLostCheckpoint) return;
        Run.ReportedLostCheckpoint = true;
        RLLog.Report(new Diagnostic(Severity.Warning, CheckpointNotWritten, Behavior, $"A checkpoint could not be written: {why}"));
    }

    void OnStageChanged(StageRef stage)
    {
        if (!IsActive || IsPreflight) return;
        if (_updating) _stageDuringUpdate = stage;
        else ApplyStageChange(stage);
    }

    void ApplyStageChange(StageRef stage)
    {
        var completed = _stage;
        _stage = stage;
        if (stage.Index > completed.Index && !completed.IsNone && Curriculum!.SaveAtCompletion && Options.Folder is { } folder)
            WriteModel(folder, RunFolder.StageComplete(completed.Index));
        Run.Progress.Clear();
        Callbacks.StageChanged(stage, Context);
    }

    void StopListening()
    {
        if (!_listening) return;
        Curriculum!.StageChanged -= _onStageChanged;
        _listening = false;
    }
}
