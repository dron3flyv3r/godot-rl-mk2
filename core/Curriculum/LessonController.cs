using System;
using System.Collections.Generic;
using GodotRL.State;
using GodotRL.Training;

namespace GodotRL.Curriculum;

/// <summary>
/// The built-in controller: resolved lessons in order, each with a goal checked after every update; ramps; revisits.
/// Without lessons (one <see cref="StageRef.None"/> table) it serves the base values: plain domain randomization.
/// <para><b>Steps in a lesson</b>: the largest step count among the behaviors, each counted from its total at the
/// lesson's start. <b>Ramps</b> move only in the lesson that sets them; the goal counts episodes (and metric values)
/// only from the table published once they reached their end, so it measures the lesson's final values. Revisit
/// draws carry their earlier lesson and never count. An episode goal keeps one window per behavior and is met only
/// when every behavior's window passes (every behavior in <see cref="CurriculumContext.StepsByBehavior"/>, which holds
/// each joined behavior before its first update); a metric goal keeps one window. Windows start empty in every lesson and must
/// be full.</para>
/// <para>Resume: the lesson, its steps, the goal windows and the change log. If the lessons changed since the save, the
/// lesson is clamped and restarts; if the lesson's goal measures something else now, its window starts empty
/// (both are <see cref="CurriculumCodes.ResumeChanged"/> warnings).</para>
/// </summary>
public sealed class LessonController : ParamController
{
    readonly IReadOnlyList<LessonTable> _lessons;
    readonly double _revisitShare;
    readonly List<StageChange> _changes = new();
    Dictionary<string, long> _start = new(StringComparer.Ordinal);
    readonly Dictionary<string, long> _totals = new(StringComparer.Ordinal);
    IReadOnlyList<ParamTable> _revisits = [];
    GoalWindows _windows = new(1);
    int _index;
    long _stepsInStage;
    /// <summary>The first table version whose episodes count for the goal; 0 while the lesson's ramps move.</summary>
    int _goalVersion;

    public LessonController(IReadOnlyList<LessonTable> lessons, double revisitShare = 0, int startLesson = 0)
        : base(FieldsOf(lessons))
    {
        _lessons = [.. lessons];
        _revisitShare = revisitShare;
        _index = Math.Clamp(startLesson, 0, _lessons.Count - 1);
        StartLesson();
    }

    public LessonTable Lesson => _lessons[_index];
    public StageRef Stage => Lesson.Stage;
    public int StageCount => Stage.IsNone ? 0 : _lessons.Count;
    public long StepsInStage => _stepsInStage;
    /// <summary>As of the last update.</summary>
    public GoalProgress Progress { get; private set; }
    public override GoalProgress? GoalProgress => Progress;
    /// <summary>Every lesson change so far, oldest first.</summary>
    public IReadOnlyList<StageChange> Changes => _changes;

    public override bool OnUpdate(CurriculumContext ctx)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        _totals.Clear();
        foreach (var (behavior, total) in ctx.StepsByBehavior) _totals[behavior] = total;
        _stepsInStage = StepsSinceStart();
        bool republished = PublishLesson(keepVersion: false);
        MarkRampsDone();
        if (Lesson.Goal is { } goal) Ingest(goal, ctx, republished);
        Progress = ComputeProgress();
        if (!Progress.Met) return republished;
        Advance(ctx.Steps);
        return true;
    }

    void Ingest(LessonGoal goal, CurriculumContext ctx, bool republished)
    {
        if (_goalVersion == 0) return;
        switch (goal.Measure)
        {
            case GoalMeasure.Steps:
                return;
            case GoalMeasure.Metric:
                if (!republished && ctx.Metrics.TryGet(goal.Metric!, out float value)) _windows.Add(GoalWindows.Run, value);
                return;
        }
        for (int i = 0; i < ctx.Episodes.Count; i++)
        {
            var e = ctx.Episodes[i];
            if (e.Stage != Stage || e.TableVersion.Number < _goalVersion || !e.TableVersion.CountsForGoals) continue;
            _windows.Add(ctx.EpisodeBehaviors[i], goal.Measure switch
            {
                GoalMeasure.SuccessRate => e.Result == EpisodeResult.Success ? 1 : 0,
                GoalMeasure.Reward => e.Reward,
                _ => e.Length,
            });
        }
    }

    GoalProgress ComputeProgress()
    {
        var goal = Lesson.Goal;
        bool rampsDone = _stepsInStage >= Lesson.RampSteps;
        if (goal is null) return new GoalProgress(Stage, null, _stepsInStage, rampsDone, double.NaN, 0, 0, false);
        bool ready = rampsDone && _stepsInStage >= goal.MinSteps;
        if (!goal.UsesWindow) return new GoalProgress(Stage, goal, _stepsInStage, rampsDone, _stepsInStage, 0, 0, ready && goal.Passes(_stepsInStage));
        var (value, count, passes) = _windows.Judge(goal.Measure == GoalMeasure.Metric ? [GoalWindows.Run] : _totals.Keys, goal);
        return new GoalProgress(Stage, goal, _stepsInStage, rampsDone, value, count, _windows.Capacity, ready && passes);
    }

    void Advance(long step)
    {
        var from = Stage;
        _index++;
        _changes.Add(new StageChange(from, Stage, step, _stepsInStage));
        _start = new Dictionary<string, long>(_totals, StringComparer.Ordinal);
        _stepsInStage = 0;
        StartLesson();
    }

    void StartLesson()
    {
        _windows = new GoalWindows(Lesson.Goal?.Window ?? 1);
        _goalVersion = 0;
        _revisits = Revisits();
        PublishLesson(keepVersion: false);
        MarkRampsDone();
        Progress = ComputeProgress();
    }

    bool PublishLesson(bool keepVersion) =>
        Publish(Stage, Lesson.Label, Lesson.DistributionsAt(_stepsInStage), _revisits, _revisits.Count > 0 ? _revisitShare : 0, keepVersion);

    void MarkRampsDone()
    {
        if (_goalVersion == 0 && _stepsInStage >= Lesson.RampSteps) _goalVersion = Current.Version.Number;
    }

    /// <summary>The earlier lessons played at their end, for revisit draws.</summary>
    IReadOnlyList<ParamTable> Revisits()
    {
        if (_revisitShare <= 0 || Stage.IsNone || _index == 0) return [];
        var tables = new ParamTable[_index];
        for (int k = 0; k < tables.Length; k++) tables[k] = _lessons[k].Played(TableVersion.Controller(1));
        return tables;
    }

    long StepsSinceStart()
    {
        long largest = 0;
        foreach (var (behavior, total) in _totals)
            largest = Math.Max(largest, total - _start.GetValueOrDefault(behavior));
        return largest;
    }

    // ---- State -------------------------------------------------------------------------------------------------

    protected override void SaveState(StateWriter w)
    {
        w.Ints("lesson", [_lessons.Count, _index, _goalVersion]);
        w.Long("steps_in_stage", _stepsInStage);
        WriteSteps(w, "start", _start);
        WriteSteps(w, "totals", _totals);
        w.Text("goal", Signature(Lesson.Goal));
        _windows.Save(w);
        var stages = new int[_changes.Count * 2];
        var steps = new double[_changes.Count * 2];
        for (int i = 0; i < _changes.Count; i++)
        {
            (stages[2 * i], stages[2 * i + 1]) = (_changes[i].From.Index, _changes[i].To.Index);
            (steps[2 * i], steps[2 * i + 1]) = (_changes[i].Step, _changes[i].StepsInStage);
        }
        w.Ints("change_stages", stages);
        w.Doubles("change_steps", steps);
    }

    protected override void LoadState(StateReader r)
    {
        var lesson = r.Ints("lesson");
        int savedCount = lesson.Length == 3 ? lesson[0] : 0, saved = lesson.Length == 3 ? lesson[1] : 0;
        int goalVersion = lesson.Length == 3 ? lesson[2] : 0;
        long stepsInStage = r.Long("steps_in_stage");
        var start = ReadSteps(r, "start");
        _totals.Clear();
        foreach (var (behavior, total) in ReadSteps(r, "totals")) _totals[behavior] = total;
        string goal = r.Text("goal");
        var stages = r.Ints("change_stages");
        var steps = r.Doubles("change_steps");
        _changes.Clear();
        for (int i = 0; i + 1 < stages.Length && i + 1 < steps.Length; i += 2)
            _changes.Add(new StageChange(new StageRef(stages[i]), new StageRef(stages[i + 1]), (long)steps[i], (long)steps[i + 1]));

        _index = Math.Clamp(saved, 0, _lessons.Count - 1);
        if (savedCount != _lessons.Count)
            r.Diagnostics.Warn(CurriculumCodes.ResumeChanged, "curriculum",
                $"The curriculum had {savedCount} lessons when it was saved and has {_lessons.Count} now; training goes on in lesson {_index}" +
                (_index == saved ? "." : $" instead of {saved}, from its start."));
        if (_index != saved)
        {
            _start = new Dictionary<string, long>(_totals, StringComparer.Ordinal);
            _stepsInStage = 0;
            _windows = new GoalWindows(Lesson.Goal?.Window ?? 1);
            _goalVersion = 0;
            _revisits = Revisits();
            PublishLesson(keepVersion: true);
            MarkRampsDone();
            Progress = ComputeProgress();
            return;
        }
        _start = start;
        _stepsInStage = stepsInStage;
        _revisits = Revisits();
        PublishLesson(keepVersion: true);
        _goalVersion = goalVersion;
        _windows = new GoalWindows(Lesson.Goal?.Window ?? 1);
        if (goal == Signature(Lesson.Goal)) _windows.Load(r);
        else
            r.Diagnostics.Warn(CurriculumCodes.ResumeChanged, "curriculum", $"Lesson {_index}'s goal changed since it was saved; its window starts empty.");
        MarkRampsDone();
        Progress = ComputeProgress();
    }

    static string Signature(LessonGoal? goal) => goal is null ? "" : $"{goal.Measure}:{goal.Metric?.Name}";

    static void WriteSteps(StateWriter w, string key, Dictionary<string, long> steps)
    {
        var names = new List<string>(steps.Keys);
        names.Sort(StringComparer.Ordinal);
        var values = new double[names.Count];
        for (int i = 0; i < values.Length; i++) values[i] = steps[names[i]];
        w.Text(key + "_names", string.Join('\n', names));
        w.Doubles(key + "_steps", values);
    }

    static Dictionary<string, long> ReadSteps(StateReader r, string key)
    {
        string names = r.Text(key + "_names");
        var values = r.Doubles(key + "_steps");
        var steps = new Dictionary<string, long>(StringComparer.Ordinal);
        if (names.Length == 0) return steps;
        var split = names.Split('\n');
        for (int i = 0; i < split.Length && i < values.Length; i++) steps[split[i]] = (long)values[i];
        return steps;
    }

    static Fields.FieldSchema FieldsOf(IReadOnlyList<LessonTable> lessons)
    {
        ArgumentNullException.ThrowIfNull(lessons);
        if (lessons.Count == 0) throw new ArgumentException("A lesson controller needs at least one resolved table.", nameof(lessons));
        return lessons[0].Fields;
    }
}
