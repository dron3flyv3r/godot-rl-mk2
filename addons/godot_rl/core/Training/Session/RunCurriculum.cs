using System.Text.Json;
using GodotRL.Curriculum;
using GodotRL.Discovery;
using GodotRL.Keys;

namespace GodotRL.Training.Session;

/// <summary>
/// Where the curriculum stands, written as the <c>curriculum</c> section of a session that has lessons: the steps the
/// current lesson ran, whether its ramps reached their end and, when the lesson has a goal, what it measures, the side
/// of the threshold that passes, the measure's value now (left out while its window is empty), the window's fill and
/// whether the goal is met. The lesson's number and the count are the <c>progress</c> section's.
/// </summary>
public sealed class RunCurriculum : TrainingCallback, IRunSection
{
    public const string Section = "curriculum";

    /// <summary>The keys of the <c>curriculum</c> section; a key whose value is unknown is left out.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_curriculum.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunCurriculum.Section, StepsInLesson = "steps_in_lesson", RampsDone = "ramps_done", Goal = "goal",
            Compare = "compare", Threshold = "threshold", Value = "value", Format = "format", WindowCount = "window_count",
            WindowSize = "window_size", MinSteps = "min_steps", Met = "met";
    }

    public static readonly RunSectionKey SectionKey = new(Section);

    TrainingContext? _context;

    public RunSectionKey Key => SectionKey;

    public override void OnTrainingStarted(TrainingContext ctx) => _context = ctx;

    public void Write(Utf8JsonWriter json)
    {
        if (_context?.LessonGoal is not { } progress) return;
        json.WriteNumber(Keys.StepsInLesson, progress.StepsInStage);
        json.WriteBoolean(Keys.RampsDone, progress.RampsDone);
        if (progress.Goal is not { } goal) return;
        json.WriteString(Keys.Goal, goal.Label);
        json.WriteString(Keys.Compare, RunFolder.IdOf(goal.Compare));
        json.WriteNumber(Keys.Threshold, goal.Threshold);
        if (!double.IsNaN(progress.Value)) json.WriteNumber(Keys.Value, progress.Value);
        json.WriteString(Keys.Format, RunFolder.IdOf(goal.Format));
        json.WriteNumber(Keys.WindowCount, progress.Count);
        json.WriteNumber(Keys.WindowSize, progress.Window);
        json.WriteNumber(Keys.MinSteps, goal.MinSteps);
        json.WriteBoolean(Keys.Met, progress.Met);
    }
}
