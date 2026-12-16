namespace GodotRL.Curriculum;

/// <summary>A lesson change: from, to, the run's step at the change (the largest behavior total) and the steps the finished lesson took.</summary>
public readonly record struct StageChange(StageRef From, StageRef To, long Step, long StepsInStage);
