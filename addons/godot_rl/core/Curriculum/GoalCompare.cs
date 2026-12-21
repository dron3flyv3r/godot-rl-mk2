using GodotRL.Discovery;

namespace GodotRL.Curriculum;

/// <summary>Which side of the threshold passes. Mirrored by <c>RLLessonGoal.Compare</c>.</summary>
[GdMirror(LessonGoal.Script, Member = "Compare")]
public enum GoalCompare
{
    AtLeast,
    AtMost,
}
