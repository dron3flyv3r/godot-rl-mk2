using System;
using System.Collections.Generic;

namespace GodotRL.Curriculum;

/// <summary>
/// One lesson (or a plan's base): the values it sets, by field name, and the goal that completes it. A lesson lists
/// only what changes; every other field keeps the value of the latest earlier lesson that set it, else the base's,
/// else its declared value.
/// </summary>
public sealed class Lesson
{
    public Lesson(string name, IReadOnlyDictionary<string, ParamDistribution>? values = null, LessonGoal? goal = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Values = values is null ? new Dictionary<string, ParamDistribution>() : new Dictionary<string, ParamDistribution>(values);
        Goal = goal;
    }

    public string Name { get; }
    public IReadOnlyDictionary<string, ParamDistribution> Values { get; }
    /// <summary>Required on every lesson but the last; not used on the base.</summary>
    public LessonGoal? Goal { get; }
}
