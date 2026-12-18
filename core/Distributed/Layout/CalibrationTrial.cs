namespace GodotRL.Distributed.Layout;

/// <summary>One measured layout: its speed and its speed against one process.</summary>
public readonly record struct CalibrationTrial(WorkerLayout Layout, float StepsPerSecond, float Speedup);
