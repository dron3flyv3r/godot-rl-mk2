namespace GodotRL.Training;

/// <summary>Result of an evaluation run.</summary>
public readonly record struct EvaluationResult(int Episodes, float MeanReward, float MeanLength, int PolicyVersion, int Truncated = 0);
