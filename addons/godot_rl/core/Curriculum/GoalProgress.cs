namespace GodotRL.Curriculum;

/// <summary>
/// Where the current lesson stands after an update: its goal, steps in the lesson, whether its ramps reached their
/// end, the goal's value (NaN while a window is empty; the steps for a steps goal; with one window per behavior, the
/// behavior furthest from passing), the fill of the least filled window and whether the goal is met (minimum steps,
/// ramps done, full windows that all pass).
/// </summary>
public readonly record struct GoalProgress(StageRef Stage, LessonGoal? Goal, long StepsInStage, bool RampsDone, double Value,
                                           int Count, int Window, bool Met);
