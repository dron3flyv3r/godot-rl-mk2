using System;
using System.Collections.Generic;

namespace GodotRL.Curriculum;

/// <summary>
/// A curriculum as data: the base values, the lessons in order and the revisit share. Without lessons it is plain
/// domain randomization (stage <see cref="StageRef.None"/>). <see cref="LessonTable.Resolve"/> turns it into one
/// resolved table per stage.
/// </summary>
public sealed class LessonPlan
{
    public LessonPlan(Lesson? @base, IReadOnlyList<Lesson> lessons, double revisitShare = 0)
    {
        ArgumentNullException.ThrowIfNull(lessons);
        Base = @base ?? new Lesson("");
        Lessons = [.. lessons];
        RevisitShare = revisitShare;
    }

    public Lesson Base { get; }
    public IReadOnlyList<Lesson> Lessons { get; }
    /// <summary>0 … 0.5: the share of draws that replay a uniformly chosen earlier lesson, against forgetting.</summary>
    public double RevisitShare { get; }
}
