using GodotRL.Discovery;

namespace GodotRL.Curriculum;

/// <summary>Which side of the threshold passes. Mirrored by <c>RLLessonGoal.RLCompare</c>.</summary>
[GdMirror(LessonGoal.Script, Member = "RLCompare")]
public enum GoalCompare
{
    AtLeast,
    AtMost,
}
