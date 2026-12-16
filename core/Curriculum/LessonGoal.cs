using System;
using GodotRL.Diagnostics;
using GodotRL.Keys;

namespace GodotRL.Curriculum;

/// <summary>
/// When a lesson is complete. Checked after every update, once <see cref="MinSteps"/> passed and the lesson's ramps
/// reached their end; only episodes drawn from the current lesson's final table count (no revisits, no late episodes),
/// and the window starts empty in every lesson and must be full.
/// </summary>
/// <param name="Metric">The game metric a <see cref="GoalMeasure.Metric"/> goal reads.</param>
public sealed record LessonGoal(GoalMeasure Measure, double Threshold, GoalCompare Compare = GoalCompare.AtLeast, int Window = 100,
                                long MinSteps = 0, Metric? Metric = null)
{
    /// <summary>The GDScript resource that mirrors the goal's enums.</summary>
    public const string Script = "res://addons/godot_rl/training/Curriculum/rl_lesson_goal.gd";

    public bool UsesWindow => Measure != GoalMeasure.Steps;

    /// <summary>What the goal measures, in words ("Success rate").</summary>
    public string Label => Measure switch
    {
        GoalMeasure.SuccessRate => "Success rate",
        GoalMeasure.Reward => "Mean reward",
        GoalMeasure.EpisodeLength => "Episode length",
        GoalMeasure.Steps => "Steps in the lesson",
        _ => Metric?.Label ?? "Metric",
    };

    /// <summary>How the goal's value and threshold are shown.</summary>
    public MetricFormat Format => Measure switch
    {
        GoalMeasure.SuccessRate => MetricFormat.Percent,
        GoalMeasure.Steps => MetricFormat.Count,
        GoalMeasure.Metric => Metric?.Format ?? MetricFormat.Number,
        _ => MetricFormat.Number,
    };
    public bool Passes(double value) => Compare == GoalCompare.AtLeast ? value >= Threshold : value <= Threshold;

    public void Check(string path, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        if (UsesWindow && Window < 1) diagnostics.Error(CurriculumCodes.BadGoal, path, $"The goal's window must be at least 1, not {Window}.");
        if (MinSteps < 0) diagnostics.Error(CurriculumCodes.BadGoal, path, $"The goal's minimum steps cannot be negative ({MinSteps}).");
        if (!double.IsFinite(Threshold)) diagnostics.Error(CurriculumCodes.BadGoal, path, $"The goal's threshold {Threshold} is not a finite number.");
        if (Measure == GoalMeasure.Metric && Metric is null) diagnostics.Error(CurriculumCodes.BadGoal, path, "The goal measures a metric but names none.");
    }
}
