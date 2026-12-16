using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.Keys;

namespace GodotRL.Curriculum;

/// <summary>
/// The built-in parameter source over resolved lessons: makes a <see cref="LessonController"/> per run, plays a stage
/// on its own, names the stages and listens to the metrics its goals read. Headless runs pass it to
/// <c>CurriculumDriver.Own</c>; <c>RLCurriculumLearning</c> builds one from its curriculum resource.
/// </summary>
public sealed class LessonSource : IParameterSource
{
    readonly Metric[] _metrics;

    public LessonSource(IReadOnlyList<LessonTable> lessons, double revisitShare = 0, bool saveAtCompletion = true)
    {
        ArgumentNullException.ThrowIfNull(lessons);
        if (lessons.Count == 0) throw new ArgumentException("A lesson source needs at least one resolved table.", nameof(lessons));
        Lessons = [.. lessons];
        RevisitShare = revisitShare;
        SaveAtCompletion = saveAtCompletion;
        var metrics = new List<Metric>();
        foreach (var lesson in lessons)
            if (lesson.Goal?.Metric is { } metric && !metrics.Contains(metric)) metrics.Add(metric);
        _metrics = [.. metrics];
    }

    /// <summary>Resolves <paramref name="plan"/> (<see cref="LessonTable.Resolve"/>); null when it has errors (in <paramref name="diagnostics"/>).</summary>
    public static LessonSource? From(LessonPlan plan, FieldSchema fields, float[]? declared, DiagnosticList diagnostics, bool saveAtCompletion = true)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var lessons = LessonTable.Resolve(plan, fields, declared, diagnostics);
        return lessons.Count == 0 ? null : new LessonSource(lessons, plan.RevisitShare, saveAtCompletion);
    }

    public IReadOnlyList<LessonTable> Lessons { get; }
    public double RevisitShare { get; }
    public FieldSchema Fields => Lessons[0].Fields;
    public int StageCount => Lessons[0].Stage.IsNone ? 0 : Lessons.Count;
    public bool SaveAtCompletion { get; }
    /// <summary>The stage Watch and Play draw from; <see cref="StageRef.None"/>: the current one.</summary>
    public StageRef TestStage { get; init; } = StageRef.None;
    /// <summary>The metrics the goals read (none: the controller hears no game metric).</summary>
    public IReadOnlyList<Metric>? ControllerMetrics => _metrics;

    public IParamController CreateController(CurriculumSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.Fields.Size != Fields.Size)
            throw new ArgumentException($"The setup's fields hold {setup.Fields.Size} values; the lessons' fields {Fields.Size}.", nameof(setup));
        Controller = new LessonController(Lessons, RevisitShare);
        return Controller;
    }

    /// <summary>The controller of the latest <see cref="CreateController"/>: its lesson, goal progress and changes.</summary>
    public LessonController? Controller { get; private set; }

    public string StageName(StageRef stage) => stage.Index >= 0 && stage.Index < StageCount ? Lessons[stage.Index].Label : "";

    /// <summary>The stage on its own (ramps at their end, no revisits); without lessons, <see cref="StageRef.None"/> plays the base.</summary>
    public ParamTable? TableForStage(CurriculumSetup setup, StageRef stage)
    {
        if (StageCount == 0) return stage.IsNone ? Lessons[0].Played(TableVersion.Controller(1)) : null;
        return stage.Index >= 0 && stage.Index < StageCount ? Lessons[stage.Index].Played(TableVersion.Controller(1)) : null;
    }
}
