using GodotRL.Curriculum;

namespace GodotRL.Training;

/// <summary>A progress reading: the reward the run is judged by, and the stage it came from.</summary>
public readonly record struct ProgressReading(float Reward, StageRef Stage, bool FromEvaluation);
