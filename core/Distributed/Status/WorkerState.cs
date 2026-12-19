using GodotRL.Distributed.Messages;

namespace GodotRL.Distributed.Status;

/// <summary>One worker as the learner sees it: one row of the Live page's Workers section. <paramref name="Copies"/> are the arena copies it runs.</summary>
public readonly record struct WorkerState(int Id, WorkerPhase Phase, float StepsPerSecond, int Version, int Restarts, int MaxRestarts, int Copies);
