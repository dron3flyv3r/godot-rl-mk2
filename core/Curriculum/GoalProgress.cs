namespace GodotRL.Curriculum;

/// <summary>
/// Where the current lesson stands after an update: its goal, steps in the lesson, whether its ramps reached their
/// end, the goal's value (NaN while its window is empty; the steps for a steps goal), the window's fill and whether
/// the goal is met (minimum steps, ramps done, a full window that passes).
/// </summary>
public readonly record struct GoalProgress(StageRef Stage, LessonGoal? Goal, long StepsInStage, bool RampsDone, double Value,
                                           int Count, int Window, bool Met);
