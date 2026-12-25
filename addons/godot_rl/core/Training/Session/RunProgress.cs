using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using GodotRL.Curriculum;
using GodotRL.Discovery;
using GodotRL.Keys;
using GodotRL.State;

namespace GodotRL.Training.Session;

/// <summary>
/// How far a session got, read live (a launcher's status) and written as run.json's <c>progress</c> section (a run
/// list reads it without opening metrics.bin): steps and budget, updates, episodes, wall time, speed, the recent mean
/// reward, the last evaluation's mean reward (the reading a goal checks when the run evaluates), the kept best reading and the step it was reached at, and the curriculum lesson. Saved in checkpoints, so a
/// resumed run keeps counting (episodes and wall time included). Preflight is not counted. It writes the steps and reward into every model's header
/// (<see cref="ModelOrigin"/>).
/// </summary>
public sealed class RunProgress : TrainingCallback, IStateful, IRunSection
{
    public const string Section = "progress";

    /// <summary>The keys of the <c>progress</c> section; a key whose value is unknown is left out.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_progress.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunProgress.Section, Steps = "steps", Budget = "budget", Updates = "updates",
            Episodes = "episodes", ElapsedSeconds = "elapsed_seconds", CheckpointSeconds = "checkpoint_seconds", StepsPerSecond = "steps_per_second", Reward = "reward",
            EvaluationReward = "evaluation_reward", BestReward = "best_reward", BestStep = "best_step", Lesson = "lesson", Lessons = "lessons";
    }

    TrainingContext? _context;
    ProgressReading? _seenBest;
    TimeSpan _elapsedBefore;
    TimeSpan? _checkpointAt;

    public static readonly RunSectionKey SectionKey = new(Section);

    public RunSectionKey Key => SectionKey;

    public long Steps => _context?.Clock.Steps ?? 0;
    /// <summary>The run's step budget; null without one.</summary>
    public long? Budget => _context?.Clock.TotalSteps;
    public int Updates => _context?.Clock.Updates ?? 0;
    /// <summary>Episodes ended in training (not in preflight), across resumes.</summary>
    public long Episodes { get; private set; }
    /// <summary>Wall time spent training, across resumes.</summary>
    public TimeSpan Elapsed => _context?.Elapsed ?? _elapsedBefore;
    /// <summary>The last update's speed; null before the first update.</summary>
    public float? StepsPerSecond { get; private set; }
    /// <summary>The mean reward of the current lesson's recent episodes; null before one ended.</summary>
    public float? Reward => _context is { Episodes.Count: > 0 } context ? context.Episodes.MeanReward : null;
    /// <summary>The mean reward of the last evaluation; null before one ended or in a run that does not evaluate.</summary>
    public float? EvaluationReward => _context?.LastProgress is { FromEvaluation: true } evaluated ? evaluated.Reward : null;
    /// <summary>The reading the kept best model was saved at; null before one.</summary>
    public ProgressReading? Best => _context?.BestProgress;
    /// <summary>The step count when <see cref="Best"/> was reached.</summary>
    public long BestStep { get; private set; }
    public StageRef Lesson => _context?.Stage ?? StageRef.None;
    public int Lessons => _context?.StageCount ?? 0;

    public override void OnTrainingStarted(TrainingContext ctx)
    {
        _context = ctx;
        _seenBest = ctx.BestProgress;
    }

    public override void OnEpisodeEnded(in EpisodeSummary episode, TrainingContext ctx)
    {
        if (!ctx.IsPreflight) Episodes++;
    }

    public override void OnMetrics(MetricFrame frame, TrainingContext ctx)
    {
        if (frame.TryGet(Std.Metrics.StepsPerSecond, out float speed)) StepsPerSecond = speed;
    }

    public override void OnProgress(in ProgressReading progress, TrainingContext ctx)
    {
        if (ctx.BestProgress == _seenBest) return;
        _seenBest = ctx.BestProgress;
        BestStep = ctx.Clock.Steps;
    }

    public override void OnCheckpoint(int update, string path, TrainingContext ctx) => _checkpointAt = Elapsed;

    public override void OnExport(IDictionary<string, string> metadata, TrainingContext ctx)
    {
        metadata[ModelOrigin.Steps] = ctx.Clock.Steps.ToString(CultureInfo.InvariantCulture);
        if (Reward is { } reward) metadata[ModelOrigin.Reward] = reward.ToString("R", CultureInfo.InvariantCulture);
    }

    public void Write(Utf8JsonWriter json)
    {
        json.WriteNumber(Keys.Steps, Steps);
        if (Budget is { } budget) json.WriteNumber(Keys.Budget, budget);
        json.WriteNumber(Keys.Updates, Updates);
        json.WriteNumber(Keys.Episodes, Episodes);
        json.WriteNumber(Keys.ElapsedSeconds, Elapsed.TotalSeconds);
        if (_checkpointAt is { } saved) json.WriteNumber(Keys.CheckpointSeconds, saved.TotalSeconds);
        if (StepsPerSecond is { } speed) json.WriteNumber(Keys.StepsPerSecond, speed);
        if (Reward is { } reward) json.WriteNumber(Keys.Reward, reward);
        if (EvaluationReward is { } evaluated) json.WriteNumber(Keys.EvaluationReward, evaluated);
        if (Best is { } best)
        {
            json.WriteNumber(Keys.BestReward, best.Reward);
            json.WriteNumber(Keys.BestStep, BestStep);
        }
        if (Lessons > 0 && !Lesson.IsNone)
        {
            json.WriteNumber(Keys.Lesson, Lesson.Index);
            json.WriteNumber(Keys.Lessons, Lessons);
        }
    }

    public void Save(StateWriter w)
    {
        w.Long("episodes", Episodes);
        w.Long("best_step", BestStep);
        w.Double("elapsed_seconds", Elapsed.TotalSeconds);
    }

    public void Load(StateReader r)
    {
        Episodes = r.Long("episodes");
        BestStep = r.Long("best_step");
        _elapsedBefore = TimeSpan.FromSeconds(r.Double("elapsed_seconds"));
        _checkpointAt = _elapsedBefore;
    }
}
